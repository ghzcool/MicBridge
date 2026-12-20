namespace VCamNetSampleSourceAOT;

/// <summary>
/// Shared-memory frame transport between MicBridge.exe (writer) and the media source DLL inside FrameServer (reader).
/// Layout (little endian, all offsets in bytes, header occupies one 4 KiB page):
///   0   uint32 Magic ('M','V','C','1' = 0x3143564D)
///   4   uint32 Version (1)
///   8   uint32 HeaderSize (4096)
///   12  uint32 SlotCount (3)
///   16  uint32 Width
///   20  uint32 Height
///   24  uint32 Format (1 = BGRA32 / MFVideoFormat_RGB32 memory layout)
///   28  uint32 Stride (Width * 4)
///   32  uint32 FrameBytes (Stride * Height)
///   36  uint32 Fps (nominal, 30)
///   40  int64  Sequence (seqlock: even = stable, odd = writer copying)
///   48  int64  HeartbeatMs (writer's GetTickCount64 at publish)
///   56  int32  ActiveSlot (0..2, -1 before first frame)
///   60  uint32 DataLength
///   64  int64  FrameTimestampMs (writer's GetTickCount64 when frame captured)
///   72  uint32 Generation (incremented by the writer on every published frame)
///   76  uint32 Reserved
/// Payload: 3 slots, each aligned to 4096 bytes, starting at HeaderSize.
/// </summary>
public static unsafe class SharedFrameLayout
{
    public const uint Magic = 0x3143564D; // "MVC1"
    public const uint Version = 1;
    public const int HeaderSize = 4096;
    public const uint SlotCount = 3;
    public const uint FormatBgra32 = 1;
    public const int SlotAlignment = 4096;

    public const int OffsetMagic = 0;
    public const int OffsetVersion = 4;
    public const int OffsetHeaderSize = 8;
    public const int OffsetSlotCount = 12;
    public const int OffsetWidth = 16;
    public const int OffsetHeight = 20;
    public const int OffsetFormat = 24;
    public const int OffsetStride = 28;
    public const int OffsetFrameBytes = 32;
    public const int OffsetFps = 36;
    public const int OffsetSequence = 40;
    public const int OffsetHeartbeatMs = 48;
    public const int OffsetActiveSlot = 56;
    public const int OffsetDataLength = 60;
    public const int OffsetFrameTimestampMs = 64;
    public const int OffsetGeneration = 72;
    public const int OffsetReserved = 76;

    public const int DefaultHeartbeatTimeoutMs = 1000;
    public const string DefaultSectionName = @"Global\MicBridge.VCam.Frame";
    public const string SectionOverrideEnvironmentVariable = "MICBRIDGE_VCAM_SECTION";

    // Protected DACL: SYSTEM, LOCAL SERVICE and BUILTIN\Administrators full access, INTERACTIVE read/write.
    public const string DefaultSectionSddl = "D:P(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GRGW;;;IU)";

    public static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

    public static uint ReadUInt32(byte* header, int offset) => *(uint*)(header + offset);
    public static int ReadInt32(byte* header, int offset) => *(int*)(header + offset);
    public static long ReadInt64(byte* header, int offset) => *(long*)(header + offset);

    public static void WriteUInt32(byte* header, int offset, uint value) => *(uint*)(header + offset) = value;
    public static void WriteInt32(byte* header, int offset, int value) => *(int*)(header + offset) = value;
    public static void WriteInt64(byte* header, int offset, long value) => *(long*)(header + offset) = value;
}

/// <summary>
/// Frame payload published by MicBridge.exe. The source DLL creates the section (it runs in the Frame Server
/// service and can create Global\ sections in session 0); the user-session app opens it for writing.
/// </summary>
public sealed unsafe partial class SharedFramePublisher : IDisposable
{
    private nint _fileMapping;
    private nint _view;
    private uint _generation;

    public string SectionName { get; }
    public uint Width { get; }
    public uint Height { get; }
    public int SlotBytes { get; }
    public int Sequence { get; private set; }
    private bool _hasLastSlot;
    private int _lastSlot;

    public SharedFramePublisher(string sectionName, uint width, uint height, int timeoutMs = 5000)
    {
        SectionName = sectionName;
        Width = width;
        Height = height;
        SlotBytes = SharedFrameLayout.Align(checked((int)(width * height * 4)), SharedFrameLayout.SlotAlignment);
        var deadline = Environment.TickCount64 + timeoutMs;
        var lastError = 0;
        while (true)
        {
            _fileMapping = OpenFileMappingW(0x0002 | 0x0004 /* FILE_MAP_READ | FILE_MAP_WRITE */, false, sectionName);
            if (_fileMapping != 0)
            {
                _view = MapViewOfFile(_fileMapping, 0x0002 | 0x0004, 0, 0, 0);
                if (_view == 0)
                {
                    lastError = Marshal.GetLastPInvokeError();
                    CloseHandle(_fileMapping);
                    _fileMapping = 0;
                }
                else
                {
                    var h = (byte*)_view;
                    if (IsCompatible(h))
                    {
                        _lastSlot = SharedFrameLayout.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot);
                        _hasLastSlot = _lastSlot >= 0;
                        _generation = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetGeneration);
                        break;
                    }

                    // The source may still be initializing the header (magic is written last).
                    UnmapViewOfFile(_view);
                    _view = 0;
                    CloseHandle(_fileMapping);
                    _fileMapping = 0;
                    lastError = 0;
                }
            }
            else
            {
                lastError = Marshal.GetLastPInvokeError();
            }

            if (Environment.TickCount64 >= deadline)
            {
                if (lastError != 0)
                    throw new Win32Exception(lastError, $"Cannot open shared section '{sectionName}'.");
                throw new InvalidOperationException("Shared frame section header does not match this frame layout.");
            }
            Thread.Sleep(50);
        }
    }

    private bool IsCompatible(byte* h)
    {
        return SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) == SharedFrameLayout.Magic &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetVersion) == SharedFrameLayout.Version &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeaderSize) == SharedFrameLayout.HeaderSize &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetSlotCount) == SharedFrameLayout.SlotCount &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetWidth) == Width &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeight) == Height &&
               SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFormat) == SharedFrameLayout.FormatBgra32;
    }

    /// <summary>
    /// Publishes one BGRA frame with standard seqlock ordering: mark sequence odd, copy payload to the next
    /// inactive slot, update header, mark sequence even. The reader never sees a torn frame or torn header.
    /// </summary>
    public void Publish(ReadOnlySpan<byte> bgra, long capturedMs)
    {
        if (_view == 0)
            throw new ObjectDisposedException(nameof(SharedFramePublisher));

        var expected = checked((int)(Width * Height * 4));
        if (bgra.Length != expected)
            throw new ArgumentException($"Expected {expected} BGRA bytes, got {bgra.Length}.", nameof(bgra));

        var h = (byte*)_view;
        var slot = _hasLastSlot ? (_lastSlot + 1) % (int)SharedFrameLayout.SlotCount : 0;
        var slotPtr = h + SharedFrameLayout.HeaderSize + slot * SlotBytes;
        _generation++;

        Interlocked.Increment(ref *(long*)(h + SharedFrameLayout.OffsetSequence)); // odd = writing
        bgra.CopyTo(new Span<byte>(slotPtr, expected));
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetWidth, Width);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetHeight, Height);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetFormat, SharedFrameLayout.FormatBgra32);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetStride, Width * 4);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetFrameBytes, (uint)expected);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetDataLength, (uint)expected);
        SharedFrameLayout.WriteInt32(h, SharedFrameLayout.OffsetActiveSlot, slot);
        SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetFrameTimestampMs, capturedMs);
        SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetHeartbeatMs, Environment.TickCount64);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetGeneration, _generation);
        SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetReserved, 0);
        Interlocked.Increment(ref *(long*)(h + SharedFrameLayout.OffsetSequence)); // even = stable

        _lastSlot = slot;
        _hasLastSlot = true;
        Sequence++;
    }

    public void Dispose()
    {
        if (_view != 0)
        {
            UnmapViewOfFile(_view);
            _view = 0;
        }
        if (_fileMapping != 0)
        {
            CloseHandle(_fileMapping);
            _fileMapping = 0;
        }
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
}

/// <summary>
/// Reader side used inside FrameServer. Creates the named section with the production DACL and maps it;
/// TryRead copies the newest complete frame if the writer heartbeat is fresh, otherwise returns false
/// (media source then shows the no-signal frame).
/// </summary>
internal sealed unsafe partial class SharedFrameReader : IDisposable
{
    private nint _fileMapping;
    private nint _view;
    private readonly uint _width;
    private readonly uint _height;
    private readonly int _frameBytes;
    private readonly int _slotBytes;
    private readonly string _sectionName;

    public long PublishedFrames { get; private set; }
    public long AcceptedFrames { get; private set; }
    public long StaleHeartbeatCount { get; private set; }
    public long TornReadCount { get; private set; }

    public SharedFrameReader(string sectionName, uint width, uint height)
    {
        _sectionName = sectionName;
        _width = width;
        _height = height;
        _frameBytes = checked((int)(width * height * 4));
        _slotBytes = SharedFrameLayout.Align(_frameBytes, SharedFrameLayout.SlotAlignment);

        var totalBytes = (uint)(SharedFrameLayout.HeaderSize + _slotBytes * (int)SharedFrameLayout.SlotCount);
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(SharedFrameLayout.DefaultSectionSddl, 1 /* SDDL_REVISION_1 */, out var securityDescriptor, out _))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "ConvertStringSecurityDescriptorToSecurityDescriptorW failed.");

        int error;
        try
        {
            var sa = new SECURITY_ATTRIBUTES
            {
                nLength = (uint)sizeof(SECURITY_ATTRIBUTES),
                lpSecurityDescriptor = securityDescriptor,
                bInheritHandle = 0,
            };
            _fileMapping = CreateFileMappingW(unchecked((nint)(-1)), &sa, 0x04 /* PAGE_READWRITE */, 0, totalBytes, sectionName);
            error = Marshal.GetLastPInvokeError();
        }
        finally
        {
            LocalFree(securityDescriptor);
        }

        if (_fileMapping == 0)
            throw new Win32Exception(error, $"CreateFileMappingW('{sectionName}') failed.");

        _view = MapViewOfFile(_fileMapping, 0x0002 | 0x0004, 0, 0, 0);
        if (_view == 0)
        {
            var err = Marshal.GetLastPInvokeError();
            CloseHandle(_fileMapping);
            _fileMapping = 0;
            throw new Win32Exception(err, "MapViewOfFile failed.");
        }

        // A fresh section has all-zero content (including magic/sequence/heartbeat). If the section already
        // existed (another FrameServer instance is creating it), wait briefly for the header to appear.
        var h = (byte*)_view;
        if (error == 183 /* ERROR_ALREADY_EXISTS */)
        {
            for (var i = 0; i < 40 && SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) == 0; i++)
                Thread.Sleep(25);
        }

        if (SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) == 0)
        {
            SharedFrameLayout.WriteInt32(h, SharedFrameLayout.OffsetActiveSlot, -1);
            SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetSequence, 0);
            SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetHeartbeatMs, 0);
            SharedFrameLayout.WriteInt64(h, SharedFrameLayout.OffsetFrameTimestampMs, 0);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetDataLength, 0);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetVersion, SharedFrameLayout.Version);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetHeaderSize, SharedFrameLayout.HeaderSize);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetSlotCount, SharedFrameLayout.SlotCount);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetWidth, width);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetHeight, height);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetFormat, SharedFrameLayout.FormatBgra32);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetStride, width * 4);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetFrameBytes, (uint)_frameBytes);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetFps, 30);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetGeneration, 1);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetReserved, 0);
            SharedFrameLayout.WriteUInt32(h, SharedFrameLayout.OffsetMagic, SharedFrameLayout.Magic);
        }
        else if (SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) != SharedFrameLayout.Magic ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetVersion) != SharedFrameLayout.Version ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeaderSize) != SharedFrameLayout.HeaderSize ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetSlotCount) != SharedFrameLayout.SlotCount ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetWidth) != width ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeight) != height ||
                 SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFormat) != SharedFrameLayout.FormatBgra32)
        {
            Dispose();
            throw new InvalidOperationException($"Existing shared section '{sectionName}' has incompatible layout.");
        }
    }

    public bool TryRead(Span<byte> destination, out long frameTimestampMs, out int heartbeatAgeMs)
    {
        frameTimestampMs = 0;
        heartbeatAgeMs = int.MaxValue;
        if (_view == 0)
            return false;
        if (destination.Length < _frameBytes)
            throw new ArgumentException("Destination is too small.", nameof(destination));

        var h = (byte*)_view;
        if (SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetMagic) != SharedFrameLayout.Magic)
            return false;

        var now = Environment.TickCount64;
        var seqOffset = (long*)(h + SharedFrameLayout.OffsetSequence);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var s1 = Volatile.Read(ref *seqOffset);
            if ((s1 & 1) != 0)
            {
                TornReadCount++;
                Thread.SpinWait(50);
                continue;
            }

            var width = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetWidth);
            var height = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetHeight);
            var format = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFormat);
            var stride = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetStride);
            var frameBytes = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetFrameBytes);
            var dataLength = SharedFrameLayout.ReadUInt32(h, SharedFrameLayout.OffsetDataLength);
            var activeSlot = SharedFrameLayout.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot);
            var heartbeat = SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetHeartbeatMs);
            var timestamp = SharedFrameLayout.ReadInt64(h, SharedFrameLayout.OffsetFrameTimestampMs);

            if (width != _width || height != _height || format != SharedFrameLayout.FormatBgra32 ||
                stride != _width * 4 || frameBytes != (uint)_frameBytes || dataLength != (uint)_frameBytes ||
                activeSlot < 0 || activeSlot >= (int)SharedFrameLayout.SlotCount || heartbeat <= 0)
            {
                if (Volatile.Read(ref *seqOffset) == s1)
                    return false;
                continue;
            }

            var slotPtr = h + SharedFrameLayout.HeaderSize + activeSlot * _slotBytes;
            new ReadOnlySpan<byte>(slotPtr, _frameBytes).CopyTo(destination);

            var s2 = Volatile.Read(ref *seqOffset);
            if (s1 != s2 || (s2 & 1) != 0)
            {
                TornReadCount++;
                continue;
            }

            frameTimestampMs = timestamp;
            heartbeatAgeMs = checked((int)Math.Clamp(now - heartbeat, 0, int.MaxValue));
            if (heartbeatAgeMs > SharedFrameLayout.DefaultHeartbeatTimeoutMs)
            {
                StaleHeartbeatCount++;
                return false;
            }

            AcceptedFrames++;
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        if (_view != 0)
        {
            UnmapViewOfFile(_view);
            _view = 0;
        }
        if (_fileMapping != 0)
        {
            CloseHandle(_fileMapping);
            _fileMapping = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES
    {
        public uint nLength;
        public nint lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [LibraryImport("advapi32.dll", EntryPoint = "ConvertStringSecurityDescriptorToSecurityDescriptorW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string stringSecurityDescriptor, uint stringSDRevision, out nint securityDescriptor, out uint securityDescriptorSize);

    [LibraryImport("kernel32.dll", EntryPoint = "LocalFree", SetLastError = true)]
    private static partial nint LocalFree(nint hMem);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileMappingW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFileMappingW(nint fileHandle, SECURITY_ATTRIBUTES* fileMappingAttributes, uint protect, uint maximumSizeHigh, uint maximumSizeLow, string? name);

    [LibraryImport("kernel32.dll", EntryPoint = "MapViewOfFile", SetLastError = true)]
    private static partial nint MapViewOfFile(nint fileMappingObject, uint desiredAccess, uint fileOffsetHigh, uint fileOffsetLow, nuint numberOfBytesToMap);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnmapViewOfFile(nint baseAddress);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
