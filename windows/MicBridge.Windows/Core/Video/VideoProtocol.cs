using System.Buffers.Binary;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MicBridge.Core.Localization;

namespace MicBridge.Core.Video;

public static class VideoProtocolConstants
{
    public const int HeaderSize = 16;
    public const uint Magic = 0x3156424D; // bytes "MBV1" little-endian
    public const uint MaxPayloadLength = 4_000_000;

    public const byte TypeHello = 1;
    public const byte TypeAck = 2;
    public const byte TypeFrame = 3;
    public const byte TypePing = 5;
    public const byte TypePong = 6;
    public const byte TypeError = 7;
    public const byte TypeBye = 8;

    public const int FrameHeaderSize = 16;
    public const int MinDimension = 16;
    public const int MaxDimension = 1920;
    public const int MinJpegLength = 100;
    public const int MaxJpegLength = 3_000_000;
    public const int NegotiatedWidth = 1280;
    public const int NegotiatedHeight = 720;
    public const int NegotiatedFps = 15;
    public const int MinFps = 1;
    public const int MaxFps = 30;

    public const int HelloTimeoutMs = 3000;
    public const int PingIntervalMs = 2000;
    public const int InactivityTimeoutMs = 6000;
    public const int SendTimeoutMs = 1500;
    public const int ServerTargetFps = 30;
    public const int PublishMinIntervalMs = 33;
}

public sealed class VideoProtocolException : Exception
{
    public string ErrorCode { get; }
    public VideoProtocolException(string errorCode, string message) : base(message) => ErrorCode = errorCode;
}

public readonly record struct VideoFrameHeader(byte Type, byte Flags, ushort Reserved, uint Seq, uint Length);

public static class VideoFrameCodec
{
    public static byte[] Encode(byte type, uint seq, ReadOnlySpan<byte> payload, byte flags = 0)
    {
        if (payload.Length > VideoProtocolConstants.MaxPayloadLength)
            throw new ArgumentOutOfRangeException(nameof(payload), "Video payload is too large");
        var buffer = new byte[VideoProtocolConstants.HeaderSize + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(0, 4), VideoProtocolConstants.Magic);
        buffer[4] = type;
        buffer[5] = flags;
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(6, 2), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(8, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(12, 4), (uint)payload.Length);
        payload.CopyTo(buffer.AsSpan(VideoProtocolConstants.HeaderSize));
        return buffer;
    }

    public static bool TryParseHeader(ReadOnlySpan<byte> buffer, out VideoFrameHeader header, out string error)
    {
        header = default;
        error = string.Empty;
        if (buffer.Length < VideoProtocolConstants.HeaderSize)
        {
            error = "incomplete video frame header";
            return false;
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(0, 4)) != VideoProtocolConstants.Magic)
        {
            error = "invalid video frame magic";
            return false;
        }
        byte type = buffer[4];
        byte flags = buffer[5];
        ushort reserved = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(6, 2));
        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(8, 4));
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(12, 4));
        if (length > VideoProtocolConstants.MaxPayloadLength)
        {
            error = "video frame payload is too large";
            return false;
        }
        header = new VideoFrameHeader(type, flags, reserved, seq, length);
        return true;
    }

    public static bool IsKnownType(byte type) => type is VideoProtocolConstants.TypeHello
        or VideoProtocolConstants.TypeAck
        or VideoProtocolConstants.TypeFrame
        or VideoProtocolConstants.TypePing
        or VideoProtocolConstants.TypePong
        or VideoProtocolConstants.TypeError
        or VideoProtocolConstants.TypeBye;

    public static async Task<(VideoFrameHeader Header, byte[] Payload)> ReadFrameAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[] headerBytes = new byte[VideoProtocolConstants.HeaderSize];
        await stream.ReadExactlyAsync(headerBytes, cancellationToken).ConfigureAwait(false);
        if (!TryParseHeader(headerBytes, out var header, out string error))
            throw new VideoProtocolException("protocol_error", error);
        byte[] payload = new byte[header.Length];
        if (payload.Length > 0)
            await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
        return (header, payload);
    }
}

public readonly record struct VideoFrameInfo(ulong PtsMs, int Width, int Height, int JpegLength);

public sealed record VideoJpegFrame(ulong PtsMs, int Width, int Height, byte[] Jpeg);

public static class VideoFrameParser
{
    public static bool TryParseFrameInfo(ReadOnlySpan<byte> payload, out VideoFrameInfo info, out string error)
    {
        info = default;
        error = string.Empty;
        if (payload.Length < VideoProtocolConstants.FrameHeaderSize)
        {
            error = "frame payload is shorter than 16 bytes";
            return false;
        }
        ulong pts = BinaryPrimitives.ReadUInt64LittleEndian(payload.Slice(0, 8));
        int width = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(8, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(10, 2));
        uint jpegLen = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(12, 4));
        if (width < VideoProtocolConstants.MinDimension || width > VideoProtocolConstants.MaxDimension)
        {
            error = $"frame width {width} is out of range";
            return false;
        }
        if (height < VideoProtocolConstants.MinDimension || height > VideoProtocolConstants.MaxDimension)
        {
            error = $"frame height {height} is out of range";
            return false;
        }
        if (jpegLen < VideoProtocolConstants.MinJpegLength || jpegLen > VideoProtocolConstants.MaxJpegLength)
        {
            error = $"JPEG length {jpegLen} is out of range";
            return false;
        }
        if (payload.Length != VideoProtocolConstants.FrameHeaderSize + (int)jpegLen)
        {
            error = $"frame payload length {payload.Length} does not match 16 + {jpegLen}";
            return false;
        }
        info = new VideoFrameInfo(pts, width, height, (int)jpegLen);
        return true;
    }

    public static bool TryParseFrame(ReadOnlySpan<byte> payload, out VideoJpegFrame? frame, out string error)
    {
        frame = null;
        if (!TryParseFrameInfo(payload, out var info, out error))
            return false;
        frame = new VideoJpegFrame(info.PtsMs, info.Width, info.Height, payload.Slice(VideoProtocolConstants.FrameHeaderSize, info.JpegLength).ToArray());
        return true;
    }
}

public sealed record VideoHello(string App, string Version, string Device, string Codec, int Width, int Height, int Fps);

public enum VideoHelloParseStatus
{
    Ok,
    Unsupported,
    InvalidJson,
}

public static class VideoHelloParser
{
    public static (VideoHelloParseStatus Status, VideoHello? Hello, string Error) Parse(byte[] payload)
    {
        if (payload == null || payload.Length == 0)
            return (VideoHelloParseStatus.InvalidJson, null, "empty HELLO payload");
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (VideoHelloParseStatus.InvalidJson, null, "HELLO must be a JSON object");

            string app = ReadString(root, "app") ?? string.Empty;
            string version = ReadString(root, "version") ?? string.Empty;
            string device = ReadString(root, "device") ?? string.Empty;
            string? codec = ReadString(root, "codec");
            if (codec == null || !TryGetInt(root, "width", out int width) || !TryGetInt(root, "height", out int height) || !TryGetInt(root, "fps", out int fps))
                return (VideoHelloParseStatus.Unsupported, null, "missing or invalid video parameters");

            if (!string.Equals(codec, "mjpeg", StringComparison.OrdinalIgnoreCase) ||
                width < VideoProtocolConstants.MinDimension || width > VideoProtocolConstants.MaxDimension ||
                height < VideoProtocolConstants.MinDimension || height > VideoProtocolConstants.MaxDimension ||
                fps < VideoProtocolConstants.MinFps || fps > VideoProtocolConstants.MaxFps)
            {
                return (VideoHelloParseStatus.Unsupported, null, "unsupported video parameters");
            }

            return (VideoHelloParseStatus.Ok, new VideoHello(app, version, device, "mjpeg", width, height, fps), string.Empty);
        }
        catch (JsonException ex)
        {
            return (VideoHelloParseStatus.InvalidJson, null, ex.Message);
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            return null;
        return prop.GetString();
    }

    private static bool TryGetInt(JsonElement root, string name, out int value)
    {
        value = 0;
        return root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out value);
    }
}

public static class VideoProtocolMessages
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static byte[] AckOk(int width, int height, int fps)
    {
        var message = new { ok = true, codec = "mjpeg", width, height, fps };
        return JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
    }

    public static byte[] AckError(string error, string message)
    {
        var payload = new { ok = false, error, message };
        return JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
    }

    public static byte[] Error(string error, string message)
    {
        var payload = new { error, message };
        return JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
    }

    public static string UnsupportedVideoMessage() => Loc.T(L.VideoErrorUnsupported);
    public static string NotConnectedMessage() => Loc.T(L.VideoErrorNotConnected);
    public static string ProtocolErrorMessage() => Loc.T(L.VideoErrorProtocol);
}
