using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MicBridge.Core.Video;

/// <summary>
/// Раскладка разделяемой памяти кадров MicBridge Virtual Camera (docs/webcam.md §2.2).
/// Заголовок занимает 4096 байт, далее 3 слота BGRA32 1280×720 (выровнены до 4096).
/// </summary>
public static class SharedFrameLayout
{
    public const uint Magic = 0x3143564D; // bytes "MVC1"
    public const uint Version = 1;
    public const int HeaderSize = 4096;
    public const uint SlotCount = 3;
    public const uint FormatBgra32 = 1;
    public const int SlotAlignment = 4096;
    public const uint DefaultWidth = 1280;
    public const uint DefaultHeight = 720;
    public const uint DefaultFps = 30;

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

    public const string DefaultSectionName = @"Global\MicBridge.VCam.Frame";
    public const string SectionEnvVar = "MICBRIDGE_VCAM_SECTION";
    public const int HeartbeatTimeoutMs = 1000;

    public static string ResolveSectionName()
    {
        string? env = Environment.GetEnvironmentVariable(SectionEnvVar)?.Trim();
        return string.IsNullOrEmpty(env) ? DefaultSectionName : env;
    }

    public static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

    public static int FrameBytes(uint width, uint height) => checked((int)(width * height * 4));

    public static int SlotBytes(uint width, uint height) => Align(FrameBytes(width, height), SlotAlignment);

    public static int TotalBytes(uint width = DefaultWidth, uint height = DefaultHeight) =>
        HeaderSize + SlotBytes(width, height) * (int)SlotCount;
}

/// <summary>Писатель кадров MicBridge.exe: открывает существующую секцию, созданную media source, и публикует BGRA32.</summary>
public sealed class SharedFramePublisher : IVideoFramePublisher
{
    private nint _fileMapping;
    private nint _view;
    private bool _hasLastSlot;
    private int _lastSlot;
    private uint _generation;

    public string SectionName { get; }
    public uint Width { get; }
    public uint Height { get; }
    public int SlotBytes { get; }
    public int Sequence { get; private set; }
    public bool IsOpen => _view != 0;

    public SharedFramePublisher(string? sectionName = null, uint width = SharedFrameLayout.DefaultWidth, uint height = SharedFrameLayout.DefaultHeight, int timeoutMs = 5000)
    {
        if (width == 0 || height == 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Frame dimensions must be positive");
        SectionName = string.IsNullOrWhiteSpace(sectionName) ? SharedFrameLayout.ResolveSectionName() : sectionName!;
        Width = width;
        Height = height;
        SlotBytes = SharedFrameLayout.SlotBytes(width, height);

        long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
        while (true)
        {
            _fileMapping = OpenFileMappingW(0x0002 | 0x0004, false, SectionName);
            if (_fileMapping != 0)
                break;
            if (Environment.TickCount64 >= deadline)
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Cannot open shared section '{SectionName}'.");
            Thread.Sleep(50);
        }

        _view = MapViewOfFile(_fileMapping, 0x0002 | 0x0004, 0, 0, 0);
        if (_view == 0)
        {
            int err = Marshal.GetLastWin32Error();
            CloseHandle(_fileMapping);
            _fileMapping = 0;
            throw new Win32Exception(err, "MapViewOfFile failed.");
        }

        unsafe
        {
            byte* h = (byte*)_view;
            if (SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetMagic) != SharedFrameLayout.Magic ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetVersion) != SharedFrameLayout.Version ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetHeaderSize) != SharedFrameLayout.HeaderSize ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetWidth) != width ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetHeight) != height ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetFormat) != SharedFrameLayout.FormatBgra32 ||
                SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetSlotCount) != SharedFrameLayout.SlotCount)
            {
                Dispose();
                throw new InvalidOperationException("Shared frame section header does not match this frame layout.");
            }
            _lastSlot = SharedFrameMemory.ReadInt32(h, SharedFrameLayout.OffsetActiveSlot);
            _hasLastSlot = _lastSlot >= 0 && _lastSlot < (int)SharedFrameLayout.SlotCount;
            _generation = SharedFrameMemory.ReadUInt32(h, SharedFrameLayout.OffsetGeneration);
        }
    }

    public unsafe void Publish(ReadOnlySpan<byte> bgra, long capturedMs)
    {
        if (_view == 0)
            throw new ObjectDisposedException(nameof(SharedFramePublisher));
        int expected = SharedFrameLayout.FrameBytes(Width, Height);
        if (bgra.Length != expected)
            throw new ArgumentException($"Expected {expected} BGRA bytes, got {bgra.Length}.", nameof(bgra));

        byte* h = (byte*)_view;
        int slot = _hasLastSlot ? (_lastSlot + 1) % (int)SharedFrameLayout.SlotCount : 0;
        byte* slotPtr = h + SharedFrameLayout.HeaderSize + slot * SlotBytes;

        Interlocked.Increment(ref *(long*)(h + SharedFrameLayout.OffsetSequence)); // odd = writing
        bgra.CopyTo(new Span<byte>(slotPtr, expected));
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetWidth, Width);
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetHeight, Height);
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetFormat, SharedFrameLayout.FormatBgra32);
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetStride, Width * 4);
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetFrameBytes, (uint)expected);
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetDataLength, (uint)expected);
        SharedFrameMemory.WriteInt32(h, SharedFrameLayout.OffsetActiveSlot, slot);
        SharedFrameMemory.WriteInt64(h, SharedFrameLayout.OffsetFrameTimestampMs, capturedMs);
        SharedFrameMemory.WriteInt64(h, SharedFrameLayout.OffsetHeartbeatMs, Environment.TickCount64);
        _generation++;
        SharedFrameMemory.WriteUInt32(h, SharedFrameLayout.OffsetGeneration, _generation);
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

    [DllImport("kernel32.dll", EntryPoint = "OpenFileMappingW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenFileMappingW(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint MapViewOfFile(nint fileMappingObject, uint desiredAccess, uint fileOffsetHigh, uint fileOffsetLow, nuint numberOfBytesToMap);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnmapViewOfFile(nint baseAddress);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}

internal static unsafe class SharedFrameMemory
{
    public static uint ReadUInt32(byte* header, int offset) => *(uint*)(header + offset);
    public static int ReadInt32(byte* header, int offset) => *(int*)(header + offset);
    public static long ReadInt64(byte* header, int offset) => *(long*)(header + offset);
    public static void WriteUInt32(byte* header, int offset, uint value) => *(uint*)(header + offset) = value;
    public static void WriteInt32(byte* header, int offset, int value) => *(int*)(header + offset) = value;
    public static void WriteInt64(byte* header, int offset, long value) => *(long*)(header + offset) = value;
}
