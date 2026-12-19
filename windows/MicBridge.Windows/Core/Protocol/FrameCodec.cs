using System.Buffers.Binary;
using MicBridge.Core.Localization;

namespace MicBridge.Core.Protocol;

public enum FrameType : byte
{
    Hello = 1,
    HelloAck = 2,
    Audio = 3,
    State = 4,
    Ping = 5,
    Pong = 6,
    Error = 7,
    Bye = 8,
    Speaker = 9,
    PcAudio = 10,
    SpeakerStatus = 11,
}

public static class ProtocolConstants
{
    public const byte Magic0 = 0x4D; // 'M'
    public const byte Magic1 = 0x42; // 'B'
    public const byte Version = 0x01;
    public const int HeaderSize = 12;
    public const int MaxPayloadLength = 16384;
    public const int AudioPayloadLength = 1920;
    public const int PcAudioPayloadLength = 1920;
    public const int StatePayloadLength = 1;
    public const int SpeakerPayloadLength = 1;
    public const int SpeakerStatusMaxPayloadLength = 1024;
    public const int SampleRate = 48000;
    public const int Channels = 1;
    public const int Bits = 16;
    public const int FrameSamples = 960;
}

public readonly record struct FrameHeader(byte Version, FrameType Type, uint Seq, uint Length);

/// <summary>Ошибка протокола: неверный заголовок кадра, неизвестный тип, превышение лимита payload и т. п.</summary>
public sealed class ProtocolException : Exception
{
    public string ErrorCode { get; }

    public ProtocolException(string errorCode, string message) : base(message)
    {
        ErrorCode = errorCode;
    }
}

public static class FrameCodec
{
    /// <summary>Проверяет 12-байтовый заголовок кадра.</summary>
    public static bool TryParseHeader(ReadOnlySpan<byte> header, out FrameHeader parsed, out string error)
    {
        parsed = default;
        error = string.Empty;

        if (header.Length != ProtocolConstants.HeaderSize)
        {
            error = Loc.T(L.ProtoIncompleteHeader);
            return false;
        }

        if (header[0] != ProtocolConstants.Magic0 || header[1] != ProtocolConstants.Magic1)
        {
            error = Loc.T(L.ProtoBadMagic);
            return false;
        }

        byte version = header[2];
        if (version != ProtocolConstants.Version)
        {
            error = Loc.T(L.ProtoUnsupportedVersion);
            return false;
        }

        byte typeCode = header[3];
        if (typeCode < (byte)FrameType.Hello || typeCode > (byte)FrameType.SpeakerStatus)
        {
            error = Loc.T(L.ProtoUnknownType);
            return false;
        }

        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(8, 4));
        if (length > ProtocolConstants.MaxPayloadLength)
        {
            error = Loc.T(L.ProtoPayloadTooLarge);
            return false;
        }

        parsed = new FrameHeader(version, (FrameType)typeCode, seq, length);
        return true;
    }

    /// <summary>Записывает кадр (заголовок + payload) в буфер. Возвращает полный размер кадра.</summary>
    public static int Encode(Span<byte> destination, FrameType type, uint seq, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > ProtocolConstants.MaxPayloadLength)
            throw new ArgumentOutOfRangeException(nameof(payload), "Payload превышает лимит 16384 байта");
        if (destination.Length < ProtocolConstants.HeaderSize + payload.Length)
            throw new ArgumentException("Буфер назначения слишком мал", nameof(destination));

        destination[0] = ProtocolConstants.Magic0;
        destination[1] = ProtocolConstants.Magic1;
        destination[2] = ProtocolConstants.Version;
        destination[3] = (byte)type;
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(8, 4), (uint)payload.Length);
        payload.CopyTo(destination.Slice(ProtocolConstants.HeaderSize));
        return ProtocolConstants.HeaderSize + payload.Length;
    }

    public static byte[] Encode(FrameType type, uint seq, ReadOnlySpan<byte> payload)
    {
        var buffer = new byte[ProtocolConstants.HeaderSize + payload.Length];
        Encode(buffer, type, seq, payload);
        return buffer;
    }

    /// <summary>Читает один кадр из потока. Бросает EndOfStreamException, IOException, OperationCanceledException или ProtocolException.</summary>
    public static async ValueTask<(FrameHeader Header, byte[] Payload)> ReadFrameAsync(Stream stream, CancellationToken ct)
    {
        var headerBytes = new byte[ProtocolConstants.HeaderSize];
        await stream.ReadExactlyAsync(headerBytes, ct).ConfigureAwait(false);

        if (!TryParseHeader(headerBytes, out var header, out var error))
            throw new ProtocolException("protocol_error", error);

        byte[] payload;
        if (header.Length == 0)
        {
            payload = Array.Empty<byte>();
        }
        else
        {
            payload = new byte[header.Length];
            await stream.ReadExactlyAsync(payload, ct).ConfigureAwait(false);
        }

        return (header, payload);
    }
}
