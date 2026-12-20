using System.Diagnostics;
using System.Runtime.InteropServices;
using DirectN;
using DirectN.Extensions;
using DirectN.Extensions.Com;
using DirectN.Extensions.Utilities;
using VCamNetSampleSourceAOT;
using MF_EVENT_TYPE = DirectN.__MIDL___MIDL_itf_mfobjects_0000_0013_0001;

// Smoke/unit tests for MicBridge.VCam.Source:
//   --writer <section> <seconds> <mode>  child writer process (stand-in for MicBridge.exe)
//   <dll> <rgb32|nv12>                   shared-memory unit tests + COM smoke test loading the AOT DLL
//                                        directly through DllGetClassObject (no regsvr32, no registry, no FrameServer)
internal static partial class Program
{
    private const uint Width = 1280;
    private const uint Height = 720;
    private const int FrameBytes = (int)(Width * Height * 4);
    private static readonly Guid SourceClsid = new("637020d5-4c0c-458f-a398-da7cfd406771");
    private static string? _sectionName;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int DllGetClassObjectFn(ref Guid rclsid, ref Guid riid, out nint ppv);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int DllCanUnloadNowFn();

    private static async Task<int> Main(string[] args)
    {
        if (args.Length >= 4 && args[0] == "--writer")
            return RunWriter(args[1], int.Parse(args[2]), int.Parse(args[3]));

        if (args.Length < 2)
        {
            Console.WriteLine("usage: <source-aot.dll> <rgb32|nv12>");
            return 1;
        }

        var aotDll = Path.GetFullPath(args[0]);
        var useNv12 = args[1].Equals("nv12", StringComparison.OrdinalIgnoreCase);
        var formatName = useNv12 ? "NV12" : "RGB32";
        Console.WriteLine($"AOT_COM format={formatName} dll={aotDll}");

        var unitFailures = RunSharedMemoryUnitTests();
        Console.WriteLine(unitFailures == 0 ? "UNIT_RESULT=PASS" : $"UNIT_RESULT=FAIL failures={unitFailures}");

        _sectionName = $"Local\\MicBridge.VCam.Test.{Environment.ProcessId}.{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(SharedFrameLayout.SectionOverrideEnvironmentVariable, _sectionName);

        var comFailures = await RunComSmokeTest(aotDll, useNv12);
        Console.WriteLine(comFailures == 0 ? $"AOT_COM_RESULT=PASS format={formatName}" : $"AOT_COM_RESULT=FAIL format={formatName} failures={comFailures}");

        var failures = unitFailures + comFailures;
        return failures == 0 ? 0 : 2;
    }

    private static int RunWriter(string section, int seconds, int mode)
    {
        using var publisher = new SharedFramePublisher(section, Width, Height, timeoutMs: 5000);
        Console.WriteLine($"WRITER start section={section} seconds={seconds} mode={mode}");
        var deadline = Environment.TickCount64 + seconds * 1000L;
        var n = 0;
        while (Environment.TickCount64 < deadline)
        {
            var pattern = MakePattern(mode < 0 ? ((mode * -1 + n) & 1) : mode);
            publisher.Publish(pattern, Environment.TickCount64);
            n++;
            Thread.Sleep(33);
        }
        Console.WriteLine($"WRITER done frames={n}");
        return 0;
    }

    // ---------------------------------------------------------------------
    // Shared memory unit tests (production layout, seqlock, heartbeat, DACL)
    // ---------------------------------------------------------------------
    private static int RunSharedMemoryUnitTests()
    {
        var failures = 0;
        var name = $"Local\\MicBridge.VCam.Unit.{Guid.NewGuid():N}";
        using var reader = new SharedFrameReader(name, Width, Height);

        // 1. Header + DACL.
        var mapHandle = OpenFileMappingW(0x0002 | 0x0004 | 0x00020000 /* FILE_MAP_READ|WRITE|READ_CONTROL */, false, name);
        if (mapHandle == 0)
        {
            Console.WriteLine($"UNIT header: OpenFileMappingW failed err={Marshal.GetLastWin32Error()}");
            return 1;
        }
        var view = MapViewOfFile(mapHandle, 0x0002 | 0x0004, 0, 0, 0);
        try
        {
            if (view == 0)
            {
                Console.WriteLine($"UNIT header: MapViewOfFile failed err={Marshal.GetLastWin32Error()}");
                return 1;
            }
            unsafe
            {
                var h = (byte*)view;
                bool ok =
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) == SharedFrameLayout.Magic &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetVersion) == 1 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeaderSize) == 4096 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetSlotCount) == 3 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetWidth) == Width &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeight) == Height &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFormat) == 1 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetStride) == Width * 4 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFrameBytes) == (uint)FrameBytes &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFps) == 30 &&
                    SharedFrameLayout.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot) == -1 &&
                    SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetSequence) == 0 &&
                    SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetHeartbeatMs) == 0 &&
                    SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetGeneration) == 1;
                Console.WriteLine($"UNIT header: {(ok ? "OK" : "BAD")}");
                if (!ok) failures++;
            }

            var sddl = GetDaclSddl(mapHandle, out var sddlHr);
            var daclOk = sddl != null &&
                         (sddl.Contains("(A;;GA;;;SY)") || sddl.Contains("(A;;CCDCLCSWRPSDRCWDWO;;;SY)")) &&
                         (sddl.Contains("(A;;GA;;;LS)") || sddl.Contains("(A;;CCDCLCSWRPSDRCWDWO;;;LS)")) &&
                         (sddl.Contains("(A;;GA;;;BA)") || sddl.Contains("(A;;CCDCLCSWRPSDRCWDWO;;;BA)")) &&
                         (sddl.Contains("(A;;GRGW;;;IU)") || sddl.Contains("(A;;CCDCLCRC;;;IU)"));
            Console.WriteLine($"UNIT dacl: {(daclOk ? "OK" : "BAD")} hr=0x{sddlHr:X8} sddl={sddl}");
            if (!daclOk) failures++;

            // 2. No frame yet.
            var dest = new byte[FrameBytes];
            var got = reader.TryRead(dest, out _, out var age);
            Console.WriteLine($"UNIT no-frame: got={got} age={age} -> {(got ? "BAD" : "OK")}");
            if (got) failures++;

            using var publisher = new SharedFramePublisher(name, Width, Height, timeoutMs: 1000);
            var patternA = MakeSolid(10, 20, 30);
            var patternB = MakeSolid(200, 100, 50);

            // 3. First frame.
            var tsA = Environment.TickCount64 - 10;
            publisher.Publish(patternA, tsA);
            got = reader.TryRead(dest, out var ts, out age);
            var okFrame = got && dest.AsSpan().SequenceEqual(patternA) && ts == tsA && age >= 0 && age <= 1000;
            unsafe
            {
                var h = (byte*)view;
                okFrame &= SharedFrameLayout.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot) == 0 &&
                           SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetSequence) == 2 &&
                           SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetGeneration) == 2 &&
                           SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetDataLength) == (uint)FrameBytes &&
                           SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetFrameTimestampMs) == tsA &&
                           SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetHeartbeatMs) > 0;
            }
            Console.WriteLine($"UNIT frame-a: {(okFrame ? "OK" : "BAD")} age={age}");
            if (!okFrame) failures++;

            // 4. Second frame (slot rotation + generation increment).
            var tsB = Environment.TickCount64;
            publisher.Publish(patternB, tsB);
            got = reader.TryRead(dest, out ts, out age);
            var okB = got && dest.AsSpan().SequenceEqual(patternB) && ts == tsB;
            unsafe
            {
                var h = (byte*)view;
                okB &= SharedFrameLayout.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot) == 1 &&
                       SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetSequence) == 4 &&
                       SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetGeneration) == 3;
            }
            Console.WriteLine($"UNIT frame-b: {(okB ? "OK" : "BAD")} accepted={reader.AcceptedFrames}");
            if (!okB) failures++;

            // 5. Torn read: odd sequence must be rejected and counted.
            var tornBefore = reader.TornReadCount;
            unsafe
            {
                var h = (byte*)view;
                var seq = (long*)(h + SharedFrameLayout.OffsetSequence);
                Interlocked.Increment(ref *seq); // odd = writer copying
            }
            got = reader.TryRead(dest, out _, out _);
            var tornOk = !got && reader.TornReadCount > tornBefore;
            Console.WriteLine($"UNIT torn-read: got={got} torn={reader.TornReadCount} -> {(tornOk ? "OK" : "BAD")}");
            if (!tornOk) failures++;
            unsafe
            {
                var h = (byte*)view;
                var seq = (long*)(h + SharedFrameLayout.OffsetSequence);
                Interlocked.Increment(ref *seq); // back to even
            }

            // 6. Stale heartbeat must be rejected and counted; fresh heartbeat accepted again.
            var staleBefore = reader.StaleHeartbeatCount;
            unsafe
            {
                var h = (byte*)view;
                SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetHeartbeatMs, Environment.TickCount64 - 5000);
            }
            got = reader.TryRead(dest, out _, out age);
            var staleOk = !got && reader.StaleHeartbeatCount > staleBefore && age > 1000;
            Console.WriteLine($"UNIT stale-heartbeat: got={got} age={age} stale={reader.StaleHeartbeatCount} -> {(staleOk ? "OK" : "BAD")}");
            if (!staleOk) failures++;

            publisher.Publish(patternA, Environment.TickCount64);
            got = reader.TryRead(dest, out _, out age);
            Console.WriteLine($"UNIT fresh-after-stale: got={got} age={age} -> {(got ? "OK" : "BAD")}");
            if (!got) failures++;

            // 7. Absent frame (ActiveSlot = -1) must be rejected.
            unsafe
            {
                var h = (byte*)view;
                SharedFrameLayout.WriteInt32(h, SharedFrameLayout.OffsetActiveSlot, -1);
            }
            got = reader.TryRead(dest, out _, out _);
            Console.WriteLine($"UNIT absent-slot: got={got} -> {(got ? "BAD" : "OK")}");
            if (got) failures++;
            unsafe
            {
                var h = (byte*)view;
                SharedFrameLayout.WriteInt32(h, SharedFrameLayout.OffsetActiveSlot, 0);
            }

            // 8. Invalid frame size rejected by publisher.
            try
            {
                publisher.Publish(new byte[10], Environment.TickCount64);
                Console.WriteLine("UNIT bad-size: no exception -> BAD");
                failures++;
            }
            catch (ArgumentException)
            {
                Console.WriteLine("UNIT bad-size: OK");
            }
        }
        finally
        {
            if (view != 0) UnmapViewOfFile(view);
            if (mapHandle != 0) CloseHandle(mapHandle);
        }
        return failures;
    }

    private static unsafe string? GetDaclSddl(nint handle, out int hr)
    {
        hr = 0;
        var r = GetSecurityInfo(handle, 6 /* SE_KERNEL_OBJECT */, 4 /* DACL_SECURITY_INFORMATION */, out _, out _, out _, out _, out var sd);
        hr = (int)r;
        if (r != 0 || sd == 0)
            return null;
        try
        {
            if (!ConvertSecurityDescriptorToStringSecurityDescriptorW(sd, 1, 4, out var str, out _))
            {
                hr = Marshal.GetLastWin32Error();
                return null;
            }
            try
            {
                return Marshal.PtrToStringUni(str);
            }
            finally
            {
                LocalFree(str);
            }
        }
        finally
        {
            LocalFree(sd);
        }
    }

    // ---------------------------------------------------------------------
    // COM smoke test: load native AOT DLL via DllGetClassObject, no registry
    // ---------------------------------------------------------------------
    private static async Task<int> RunComSmokeTest(string aotDll, bool useNv12)
    {
        var failures = 0;
        var lib = NativeLibrary.Load(aotDll);
        // All standard COM exports must be present.
        foreach (var export in new[] { "DllGetClassObject", "DllCanUnloadNow", "DllRegisterServer", "DllUnregisterServer" })
        {
            var ok = NativeLibrary.TryGetExport(lib, export, out _);
            Console.WriteLine($"EXPORT {export}: {(ok ? "OK" : "MISSING")}");
            if (!ok) failures++;
        }
        var canUnload = Marshal.GetDelegateForFunctionPointer<DllCanUnloadNowFn>(NativeLibrary.GetExport(lib, "DllCanUnloadNow"));
        var canUnloadHr = canUnload();
        Console.WriteLine($"DllCanUnloadNow=0x{(uint)canUnloadHr:X8} -> {(canUnloadHr == 1 /* S_FALSE */ ? "OK" : "BAD")}");
        if (canUnloadHr != 1) failures++;

        var fn = Marshal.GetDelegateForFunctionPointer<DllGetClassObjectFn>(NativeLibrary.GetExport(lib, "DllGetClassObject"));
        var wrongClsid = Guid.NewGuid();
        var iidFactory = typeof(IClassFactory).GUID;
        var badHr = fn(ref wrongClsid, ref iidFactory, out var badPtr);
        Console.WriteLine($"DllGetClassObject(wrong CLSID)=0x{(uint)badHr:X8} ptr={badPtr} -> {(badHr < 0 && badPtr == 0 ? "OK" : "BAD")}");
        if (!(badHr < 0 && badPtr == 0)) failures++;

        var clsid = SourceClsid;
        var hr = fn(ref clsid, ref iidFactory, out var cfPtr);
        if (hr < 0)
            throw Marshal.GetExceptionForHR(hr)!;
        using var factory = ComObject.FromPointer<IClassFactory>(cfPtr) ?? throw new Exception("No IClassFactory.");
        factory.Object.CreateInstance(0, typeof(IMFActivate).GUID, out var activatePtr).ThrowOnError();
        using var activate = ComObject.FromPointer<IMFActivate>(activatePtr) ?? throw new Exception("No IMFActivate.");
        activate.Object.ActivateObject(typeof(IMFMediaSourceEx).GUID, out var sourcePtr).ThrowOnError();
        using var source = ComObject.FromPointer<IMFMediaSourceEx>(sourcePtr) ?? throw new Exception("No source.");

        Functions.MFCreateVideoSampleAllocatorEx(typeof(IMFVideoSampleAllocatorEx).GUID, out var allocatorPtr).ThrowOnError();
        var qi = Marshal.QueryInterface(sourcePtr, typeof(IMFSampleAllocatorControl).GUID, out var allocatorControlPtr);
        if (qi != 0)
            throw new Exception($"QueryInterface(IMFSampleAllocatorControl) failed: 0x{qi:X8}");
        using var allocatorControl = ComObject.FromPointer<IMFSampleAllocatorControl>(allocatorControlPtr) ?? throw new Exception("No allocator control.");
        allocatorControl.Object.SetDefaultAllocator(0, allocatorPtr).ThrowOnError();

        source.Object.CreatePresentationDescriptor(out var pdObj).ThrowOnError();
        using var pd = new ComObject<IMFPresentationDescriptor>(pdObj);
        pd.Object.GetStreamDescriptorByIndex(0, out _, out var sdObj).ThrowOnError();
        using var sd = new ComObject<IMFStreamDescriptor>(sdObj);
        sd.Object.GetMediaTypeHandler(out var handlerObj).ThrowOnError();
        using var handler = new ComObject<IMFMediaTypeHandler>(handlerObj);

        // Stream must offer both RGB32 and NV12 (2 media types).
        handler.Object.GetMediaTypeCount(out var mediaTypeCount).ThrowOnError();
        var hasRgb32 = false;
        var hasNv12 = false;
        for (uint i = 0; i < mediaTypeCount; i++)
        {
            handler.Object.GetMediaTypeByIndex(i, out var typeObj).ThrowOnError();
            using var type = new ComObject<IMFMediaType>(typeObj);
            type.Object.GetGUID(Constants.MF_MT_SUBTYPE, out var subtype).ThrowOnError();
            if (subtype == Constants.MFVideoFormat_RGB32) hasRgb32 = true;
            if (subtype == Constants.MFVideoFormat_NV12) hasNv12 = true;
        }
        var typesOk = mediaTypeCount == 2 && hasRgb32 && hasNv12;
        Console.WriteLine($"MEDIA_TYPES count={mediaTypeCount} rgb32={hasRgb32} nv12={hasNv12} -> {(typesOk ? "OK" : "BAD")}");
        if (!typesOk) failures++;

        Functions.MFCreateMediaType(out var mtObj).ThrowOnError();
        using var mt = new ComObject<IMFMediaType>(mtObj);
        mt.Set(Constants.MF_MT_MAJOR_TYPE, Constants.MFMediaType_Video);
        mt.Set(Constants.MF_MT_SUBTYPE, useNv12 ? Constants.MFVideoFormat_NV12 : Constants.MFVideoFormat_RGB32);
        mt.SetSize(Constants.MF_MT_FRAME_SIZE, Width, Height);
        mt.Set(Constants.MF_MT_DEFAULT_STRIDE, useNv12 ? Width * 3 / 2 : Width * 4);
        mt.Set(Constants.MF_MT_INTERLACE_MODE, (uint)MFVideoInterlaceMode.MFVideoInterlace_Progressive);
        mt.Set(Constants.MF_MT_ALL_SAMPLES_INDEPENDENT, 1u);
        mt.SetRatio(Constants.MF_MT_FRAME_RATE, 30, 1);
        mt.SetRatio(Constants.MF_MT_PIXEL_ASPECT_RATIO, 1, 1);
        handler.Object.SetCurrentMediaType(mt.Object).ThrowOnError();

        pd.Object.SelectStream(0).ThrowOnError();
        source.Object.Start(pd.Object, 0, 0).ThrowOnError();

        IComObject<IMFMediaStream2>? streamWrapper = null;
        for (var i = 0; i < 10 && streamWrapper == null; i++)
        {
            source.Object.GetEvent(0, out var evtObj).ThrowOnError();
            using var evt = new ComObject<IMFMediaEvent>(evtObj);
            evt.Object.GetType(out var type).ThrowOnError();
            if (type == (uint)MF_EVENT_TYPE.MENewStream)
                streamWrapper = GetEventObject<IMFMediaStream2>(evt.Object);
        }
        if (streamWrapper == null)
            throw new Exception("No MENewStream event received from AOT source.");
        using var streamCom = streamWrapper;
        var stream = streamCom.Object;

        try
        {
            // 1. No writer -> placeholder with border + text.
            var frame = RequestFrame(stream);
            CheckPlaceholder(frame, useNv12, ref failures, "no-writer");

            // 2. External writer process feeds left=white frame, then left=black frame.
            var p0 = StartWriter(5, 0);
            try
            {
                await Task.Delay(800);
                frame = RequestFrame(stream);
                CheckDataFrame(frame, useNv12, expectMode: 0, ref failures, "external-writer-left-white");
            }
            finally { Kill(p0); }
            await Task.Delay(150);

            var p1 = StartWriter(5, 1);
            try
            {
                await Task.Delay(800);
                frame = RequestFrame(stream);
                CheckDataFrame(frame, useNv12, expectMode: 1, ref failures, "external-writer-left-black");
            }
            finally { Kill(p1); }

            // 3. Writer stopped -> after 1s heartbeat timeout the source returns the placeholder again.
            await Task.Delay(1250);
            frame = RequestFrame(stream);
            CheckPlaceholder(frame, useNv12, ref failures, "external-writer-timeout");
        }
        finally
        {
            try { source.Object.Stop(); } catch { }
        }

        return failures;
    }

    private static Process StartWriter(int seconds, int mode)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath!,
            Arguments = $"--writer \"{_sectionName}\" {seconds} {mode}",
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        var p = Process.Start(psi)!;
        Console.WriteLine($"WRITER_START pid={p.Id} args=\"--writer {_sectionName} {seconds} {mode}\"");
        return p;
    }

    private static void Kill(Process p)
    {
        try
        {
            if (!p.HasExited)
                p.Kill(entireProcessTree: true);
            p.WaitForExit(2000);
        }
        catch { }
        finally { p.Dispose(); }
    }

    private static unsafe IComObject<T> GetEventObject<T>(IMFMediaEvent evt)
    {
        evt.GetValue(out var pv).ThrowOnError();
        var vt = *(ushort*)&pv;
        if (vt != 13)
            throw new Exception($"Unexpected event PROPVARIANT vt={vt}.");
        var unk = *(nint*)((byte*)&pv + 8);
        if (unk == 0)
            throw new Exception("Event value has a null IUnknown.");
        return ComObject.FromPointer<T>(unk) ?? throw new Exception($"FromPointer<{typeof(T).Name}> returned null.");
    }

    private static byte[] RequestFrame(IMFMediaStream2 stream)
    {
        stream.RequestSample(0).ThrowOnError();
        for (var i = 0; i < 20; i++)
        {
            stream.GetEvent(0, out var evtObj).ThrowOnError();
            using var evt = new ComObject<IMFMediaEvent>(evtObj);
            evt.Object.GetType(out var type).ThrowOnError();
            if (type != (uint)MF_EVENT_TYPE.MEMediaSample)
                continue;
            using var sample = GetEventObject<IMFSample>(evt.Object);
            sample.Object.GetBufferByIndex(0, out var bufferObj).ThrowOnError();
            using var buffer = new ComObject<IMFMediaBuffer>(bufferObj);
            buffer.Object.GetCurrentLength(out var length).ThrowOnError();
            var bytes = new byte[length];
            buffer.Object.Lock(out var ptr, IntPtr.Zero, IntPtr.Zero).ThrowOnError();
            try { Marshal.Copy(ptr, bytes, 0, bytes.Length); }
            finally { buffer.Object.Unlock().ThrowOnError(); }
            return bytes;
        }
        throw new Exception("No MEMediaSample event received.");
    }

    private static void CheckPlaceholder(byte[] frame, bool useNv12, ref int failures, string label)
    {
        if (useNv12)
        {
            var expected = (int)(Width * Height * 3 / 2);
            var yBorder = frame[(Height / 4) * Width + 2];
            var yCenter = frame[(Height / 4) * Width + Width / 2];
            var brightLine1 = 0;
            var brightLine2 = 0;
            for (var y = 250; y < 350; y++)
                for (var x = 0; x < Width; x++)
                    if (frame[y * Width + x] > 180) brightLine1++;
            for (var y = 360; y < 460; y++)
                for (var x = 0; x < Width; x++)
                    if (frame[y * Width + x] > 180) brightLine2++;
            var ok = frame.Length == expected && yBorder > 20 && yBorder < 160 && yCenter < 120 &&
                     brightLine1 > 500 && brightLine2 > 500;
            Console.WriteLine($"CHECK {label}: NV12 len={frame.Length}/{expected} Y(border)={yBorder} Y(center)={yCenter} text1={brightLine1} text2={brightLine2} -> {(ok ? "OK" : "BAD")}");
            if (!ok) failures++;
        }
        else
        {
            var expected = (int)(Width * Height * 4);
            var corner = (frame[0], frame[1], frame[2]);
            var ci = ((int)(Height / 2) * (int)Width + (int)(Width / 2)) * 4;
            var center = (frame[ci], frame[ci + 1], frame[ci + 2]);
            var brightLine1 = 0;
            var brightLine2 = 0;
            for (var y = 250; y < 350; y++)
                for (var x = 0; x < Width; x++)
                {
                    var o = (y * Width + x) * 4;
                    if (frame[o] > 180 && frame[o + 1] > 180 && frame[o + 2] > 180) brightLine1++;
                }
            for (var y = 360; y < 460; y++)
                for (var x = 0; x < Width; x++)
                {
                    var o = (y * Width + x) * 4;
                    if (frame[o] > 150 && frame[o + 1] > 150 && frame[o + 2] > 150) brightLine2++;
                }
            var ok = frame.Length == expected &&
                     corner == (30, 30, 220) &&
                     center == (40, 42, 46) &&
                     brightLine1 > 500 && brightLine2 > 500;
            Console.WriteLine($"CHECK {label}: RGB32 len={frame.Length}/{expected} corner=({corner.Item1},{corner.Item2},{corner.Item3}) center=({center.Item1},{center.Item2},{center.Item3}) text1={brightLine1} text2={brightLine2} -> {(ok ? "OK" : "BAD")}");
            if (!ok) failures++;
        }
    }

    private static void CheckDataFrame(byte[] frame, bool useNv12, int expectMode, ref int failures, string label)
    {
        var leftX = Width / 4;
        var rightX = Width * 3 / 4;
        var y = Height / 2;
        if (useNv12)
        {
            var yl = frame[y * Width + leftX];
            var yr = frame[y * Width + rightX];
            var ok = frame.Length == Width * Height * 3 / 2 &&
                     ((expectMode == 0 && yl >= 200 && yr < 50) || (expectMode == 1 && yl < 50 && yr >= 200));
            Console.WriteLine($"CHECK {label}: NV12 Y(left)={yl} Y(right)={yr} -> {(ok ? "OK" : "BAD")}");
            if (!ok) failures++;
        }
        else
        {
            var li = (y * Width + leftX) * 4;
            var ri = (y * Width + rightX) * 4;
            var leftWhite = frame[li] == 255 && frame[li + 1] == 255 && frame[li + 2] == 255;
            var rightWhite = frame[ri] == 255 && frame[ri + 1] == 255 && frame[ri + 2] == 255;
            var ok = frame.Length == Width * Height * 4 &&
                     ((expectMode == 0 && leftWhite && !rightWhite) || (expectMode == 1 && !leftWhite && rightWhite));
            Console.WriteLine($"CHECK {label}: RGB32 left=({frame[li]},{frame[li + 1]},{frame[li + 2]}) right=({frame[ri]},{frame[ri + 1]},{frame[ri + 2]}) -> {(ok ? "OK" : "BAD")}");
            if (!ok) failures++;
        }
    }

    private static byte[] MakePattern(int mode)
    {
        var bytes = new byte[checked((int)(Width * Height * 4))];
        var half = Width / 2;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var white = (mode == 0) ? x < half : x >= half;
                var i = (int)((y * Width + x) * 4);
                var v = white ? (byte)255 : (byte)0;
                bytes[i] = v;
                bytes[i + 1] = v;
                bytes[i + 2] = v;
                bytes[i + 3] = 255;
            }
        }
        return bytes;
    }

    private static byte[] MakeSolid(byte b, byte g, byte r)
    {
        var bytes = new byte[FrameBytes];
        for (var i = 0; i < bytes.Length; i += 4)
        {
            bytes[i] = b;
            bytes[i + 1] = g;
            bytes[i + 2] = r;
            bytes[i + 3] = 255;
        }
        return bytes;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "OpenFileMappingW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint OpenFileMappingW(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, string name);

    [LibraryImport("kernel32.dll", EntryPoint = "MapViewOfFile", SetLastError = true)]
    private static partial nint MapViewOfFile(nint fileMappingObject, uint desiredAccess, uint fileOffsetHigh, uint fileOffsetLow, nuint numberOfBytesToMap);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnmapViewOfFile(nint baseAddress);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    private static partial uint GetSecurityInfo(nint handle, int objectType, uint securityInfo, out nint owner, out nint group, out nint dacl, out nint sacl, out nint securityDescriptor);

    [LibraryImport("advapi32.dll", EntryPoint = "ConvertSecurityDescriptorToStringSecurityDescriptorW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertSecurityDescriptorToStringSecurityDescriptorW(nint securityDescriptor, uint revision, uint securityInformation, out nint stringSecurityDescriptor, out uint stringSecurityDescriptorLen);

    [LibraryImport("kernel32.dll", EntryPoint = "LocalFree", SetLastError = true)]
    private static partial nint LocalFree(nint hMem);
}
