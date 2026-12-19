using System.Buffers.Binary;
using System.Text;
using MicBridge.Core.Localization;
using MicBridge.Core.Protocol;

namespace MicBridge.Tests;

public class FrameCodecTests
{
    private static byte[] Header(byte magic0, byte magic1, byte version, byte type, uint seq, uint length)
    {
        var h = new byte[12];
        h[0] = magic0;
        h[1] = magic1;
        h[2] = version;
        h[3] = type;
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4, 4), seq);
        BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(8, 4), length);
        return h;
    }

    [Fact]
    public void Encode_WritesLittleEndianHeaderAndPayload()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        var frame = FrameCodec.Encode(FrameType.Audio, 0x01020304u, payload);

        Assert.Equal(12 + 5, frame.Length);
        Assert.Equal((byte)'M', frame[0]);
        Assert.Equal((byte)'B', frame[1]);
        Assert.Equal((byte)1, frame[2]);
        Assert.Equal((byte)3, frame[3]);
        Assert.Equal(0x04, frame[4]);
        Assert.Equal(0x03, frame[5]);
        Assert.Equal(0x02, frame[6]);
        Assert.Equal(0x01, frame[7]);
        Assert.Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(8, 4)));
        Assert.Equal(payload, frame.AsSpan(12).ToArray());
    }

    [Theory]
    [InlineData(1)] // HELLO
    [InlineData(2)] // HELLO_ACK
    [InlineData(3)] // AUDIO
    [InlineData(4)] // STATE
    [InlineData(5)] // PING
    [InlineData(6)] // PONG
    [InlineData(7)] // ERROR
    [InlineData(8)] // BYE
    [InlineData(9)] // SPEAKER
    [InlineData(10)] // PC_AUDIO
    [InlineData(11)] // SPEAKER_STATUS
    public void TryParseHeader_AcceptsAllDefinedTypes(byte type)
    {
        var header = Header((byte)'M', (byte)'B', 1, type, 42, 0);
        Assert.True(FrameCodec.TryParseHeader(header, out var parsed, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal((FrameType)type, parsed.Type);
        Assert.Equal(42u, parsed.Seq);
        Assert.Equal(0u, parsed.Length);
    }

    [Fact]
    public void TryParseHeader_BadMagic_IsRejected()
    {
        var header = Header((byte)'X', (byte)'B', 1, 1, 0, 0);
        Assert.False(FrameCodec.TryParseHeader(header, out _, out var error));
        Assert.Equal(Loc.T(L.ProtoBadMagic), error);
        Assert.NotEqual(string.Empty, error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(255)]
    public void TryParseHeader_UnsupportedVersion_IsRejected(byte version)
    {
        var header = Header((byte)'M', (byte)'B', version, 1, 0, 0);
        Assert.False(FrameCodec.TryParseHeader(header, out _, out var error));
        Assert.Equal(Loc.T(L.ProtoUnsupportedVersion), error);
        Assert.NotEqual(string.Empty, error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(255)]
    public void TryParseHeader_UnknownType_IsRejected(byte type)
    {
        var header = Header((byte)'M', (byte)'B', 1, type, 0, 0);
        Assert.False(FrameCodec.TryParseHeader(header, out _, out var error));
        Assert.Equal(Loc.T(L.ProtoUnknownType), error);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void TryParseHeader_MaxPayloadLength_IsAccepted()
    {
        var header = Header((byte)'M', (byte)'B', 1, 1, 0, ProtocolConstants.MaxPayloadLength);
        Assert.True(FrameCodec.TryParseHeader(header, out var parsed, out _));
        Assert.Equal(16384u, parsed.Length);
    }

    [Fact]
    public void TryParseHeader_TooLargeLength_IsRejected()
    {
        var header = Header((byte)'M', (byte)'B', 1, 1, 0, 16385);
        Assert.False(FrameCodec.TryParseHeader(header, out _, out var error));
        Assert.Equal(Loc.T(L.ProtoPayloadTooLarge), error);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void TryParseHeader_ShortBuffer_IsRejected()
    {
        Assert.False(FrameCodec.TryParseHeader(new byte[11], out _, out _));
    }

    [Fact]
    public void Encode_TooLargePayload_Throws()
    {
        var payload = new byte[ProtocolConstants.MaxPayloadLength + 1];
        Assert.Throws<ArgumentOutOfRangeException>(() => FrameCodec.Encode(FrameType.Audio, 0, payload));
    }

    [Fact]
    public void Encode_TooSmallDestination_Throws()
    {
        var dest = new byte[12];
        Assert.Throws<ArgumentException>(() => FrameCodec.Encode(dest, FrameType.Ping, 0, new byte[1]));
    }

    [Fact]
    public async Task ReadFrameAsync_ReadsFrame_EvenWhenStreamReturnsFewBytesAtATime()
    {
        byte[] payload = Encoding.UTF8.GetBytes("{\"hello\":\"мир\"}");
        byte[] frame = FrameCodec.Encode(FrameType.Hello, 7, payload);
        using var stream = new TrickleStream(frame, maxChunk: 3);

        var (header, readPayload) = await FrameCodec.ReadFrameAsync(stream, CancellationToken.None);

        Assert.Equal(FrameType.Hello, header.Type);
        Assert.Equal(7u, header.Seq);
        Assert.Equal(payload, readPayload);
    }

    [Fact]
    public async Task ReadFrameAsync_EmptyPayload_ReturnsEmptyArray()
    {
        byte[] frame = FrameCodec.Encode(FrameType.Ping, 5, ReadOnlySpan<byte>.Empty);
        using var stream = new MemoryStream(frame);

        var (header, payload) = await FrameCodec.ReadFrameAsync(stream, CancellationToken.None);

        Assert.Equal(FrameType.Ping, header.Type);
        Assert.Equal(5u, header.Seq);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task ReadFrameAsync_BadMagic_ThrowsProtocolException()
    {
        byte[] frame = FrameCodec.Encode(FrameType.Ping, 0, ReadOnlySpan<byte>.Empty);
        frame[0] = (byte)'Z';
        using var stream = new MemoryStream(frame);

        var ex = await Assert.ThrowsAsync<ProtocolException>(() => FrameCodec.ReadFrameAsync(stream, CancellationToken.None).AsTask());
        Assert.Equal("protocol_error", ex.ErrorCode);
    }

    [Fact]
    public async Task ReadFrameAsync_TooLargeLength_ThrowsProtocolException_WithoutReadingPayload()
    {
        var header = Header((byte)'M', (byte)'B', 1, 3, 0, 20000);
        using var stream = new MemoryStream(header);

        var ex = await Assert.ThrowsAsync<ProtocolException>(() => FrameCodec.ReadFrameAsync(stream, CancellationToken.None).AsTask());
        Assert.Equal("protocol_error", ex.ErrorCode);
    }

    [Fact]
    public async Task ReadFrameAsync_TruncatedPayload_ThrowsEndOfStreamException()
    {
        byte[] frame = FrameCodec.Encode(FrameType.Audio, 0, new byte[100]);
        using var stream = new MemoryStream(frame, 0, 12 + 50);
        stream.SetLength(12 + 50);

        await Assert.ThrowsAsync<EndOfStreamException>(() => FrameCodec.ReadFrameAsync(stream, CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task ReadFrameAsync_CleanEof_ThrowsEndOfStreamException()
    {
        using var stream = new MemoryStream(Array.Empty<byte>());
        await Assert.ThrowsAsync<EndOfStreamException>(() => FrameCodec.ReadFrameAsync(stream, CancellationToken.None).AsTask());
    }

    private sealed class TrickleStream : Stream
    {
        private readonly byte[] _data;
        private readonly int _maxChunk;
        private int _pos;

        public TrickleStream(byte[] data, int maxChunk)
        {
            _data = data;
            _maxChunk = maxChunk;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;
        public override long Position { get => _pos; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = Math.Min(Math.Min(count, _maxChunk), _data.Length - _pos);
            if (n <= 0) return 0;
            Array.Copy(_data, _pos, buffer, offset, n);
            _pos += n;
            return n;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int n = Math.Min(Math.Min(buffer.Length, _maxChunk), _data.Length - _pos);
            if (n <= 0) return ValueTask.FromResult(0);
            _data.AsSpan(_pos, n).CopyTo(buffer.Span);
            _pos += n;
            return ValueTask.FromResult(n);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
