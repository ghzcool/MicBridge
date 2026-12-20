using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using MicBridge.Core;
using MicBridge.Core.Protocol;
using MicBridge.Core.Video;

namespace MicBridge.Tests;

public class VideoProtocolTests
{
    [Fact]
    public void FrameCodec_EncodeAndParseHeader_RoundTrip()
    {
        byte[] payload = Encoding.UTF8.GetBytes("hello-video");
        byte[] frame = VideoFrameCodec.Encode(VideoProtocolConstants.TypeHello, 7, payload, flags: 1);

        Assert.Equal("MBV1", Encoding.ASCII.GetString(frame, 0, 4));
        Assert.Equal(VideoProtocolConstants.TypeHello, frame[4]);
        Assert.Equal(1, frame[5]);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(6, 2)));
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(8, 4)));
        Assert.Equal((uint)payload.Length, BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(12, 4)));
        Assert.Equal(payload, frame.AsSpan(16).ToArray());

        Assert.True(VideoFrameCodec.TryParseHeader(frame.AsSpan(0, 16), out var header, out _));
        Assert.Equal(VideoProtocolConstants.TypeHello, header.Type);
        Assert.Equal(1, header.Flags);
        Assert.Equal(7u, header.Seq);
        Assert.Equal((uint)payload.Length, header.Length);
        Assert.True(VideoFrameCodec.IsKnownType(VideoProtocolConstants.TypeFrame));
        Assert.False(VideoFrameCodec.IsKnownType(4));
    }

    [Fact]
    public void FrameCodec_RejectsBadMagicIncompleteAndOversizedLength()
    {
        Assert.False(VideoFrameCodec.TryParseHeader(new byte[4], out _, out _));

        byte[] badMagic = VideoFrameCodec.Encode(VideoProtocolConstants.TypeFrame, 0, Array.Empty<byte>());
        badMagic[0] = (byte)'X';
        Assert.False(VideoFrameCodec.TryParseHeader(badMagic.AsSpan(0, 16), out _, out string err1));
        Assert.Contains("magic", err1);

        byte[] tooLarge = VideoFrameCodec.Encode(VideoProtocolConstants.TypeFrame, 0, Array.Empty<byte>());
        BinaryPrimitives.WriteUInt32LittleEndian(tooLarge.AsSpan(12, 4), VideoProtocolConstants.MaxPayloadLength + 1);
        Assert.False(VideoFrameCodec.TryParseHeader(tooLarge.AsSpan(0, 16), out _, out string err2));
        Assert.Contains("large", err2);

        Assert.Throws<ArgumentOutOfRangeException>(() => VideoFrameCodec.Encode(VideoProtocolConstants.TypeFrame, 0, new byte[VideoProtocolConstants.MaxPayloadLength + 1]));
    }

    [Fact]
    public async Task FrameCodec_ReadFrameAsync_ReadsExactPayload()
    {
        byte[] payload = { 1, 2, 3, 4, 5 };
        byte[] frame = VideoFrameCodec.Encode(VideoProtocolConstants.TypePong, 42, payload);
        using var stream = new MemoryStream(frame);

        var (header, data) = await VideoFrameCodec.ReadFrameAsync(stream, CancellationToken.None);

        Assert.Equal(VideoProtocolConstants.TypePong, header.Type);
        Assert.Equal(42u, header.Seq);
        Assert.Equal(payload, data);
    }

    [Fact]
    public async Task FrameCodec_ReadFrameAsync_InvalidMagicThrowsProtocolException()
    {
        byte[] frame = VideoFrameCodec.Encode(VideoProtocolConstants.TypeHello, 0, Encoding.UTF8.GetBytes("{}"));
        frame[0] = 0;
        using var stream = new MemoryStream(frame);
        var ex = await Assert.ThrowsAsync<VideoProtocolException>(() => VideoFrameCodec.ReadFrameAsync(stream, CancellationToken.None));
        Assert.Equal("protocol_error", ex.ErrorCode);
    }

    [Fact]
    public void HelloParser_ValidMjpegHello()
    {
        string json = "{\"app\":\"MicBridge\",\"version\":\"2.0.0\",\"device\":\"Pixel 8\",\"codec\":\"mjpeg\",\"width\":1280,\"height\":720,\"fps\":15}";
        var parsed = VideoHelloParser.Parse(Encoding.UTF8.GetBytes(json));
        Assert.Equal(VideoHelloParseStatus.Ok, parsed.Status);
        Assert.NotNull(parsed.Hello);
        Assert.Equal("MicBridge", parsed.Hello!.App);
        Assert.Equal("2.0.0", parsed.Hello.Version);
        Assert.Equal("Pixel 8", parsed.Hello.Device);
        Assert.Equal("mjpeg", parsed.Hello.Codec);
        Assert.Equal(1280, parsed.Hello.Width);
        Assert.Equal(720, parsed.Hello.Height);
        Assert.Equal(15, parsed.Hello.Fps);
    }

    [Theory]
    [InlineData("\"codec\":\"h264\",\"width\":1280,\"height\":720,\"fps\":15")]
    [InlineData("\"codec\":\"mjpeg\",\"width\":1921,\"height\":720,\"fps\":15")]
    [InlineData("\"codec\":\"mjpeg\",\"width\":1280,\"height\":15,\"fps\":15")]
    [InlineData("\"codec\":\"mjpeg\",\"width\":1280,\"height\":720,\"fps\":0")]
    [InlineData("\"codec\":\"mjpeg\",\"width\":1280,\"height\":720,\"fps\":31")]
    [InlineData("\"codec\":\"mjpeg\",\"height\":720,\"fps\":15")]
    public void HelloParser_RejectsUnsupportedParameters(string fields)
    {
        string json = $"{{\"app\":\"MicBridge\",\"version\":\"2.0.0\",\"device\":\"Pixel 8\",{fields}}}";
        var parsed = VideoHelloParser.Parse(Encoding.UTF8.GetBytes(json));
        Assert.Equal(VideoHelloParseStatus.Unsupported, parsed.Status);
        Assert.Null(parsed.Hello);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    public void HelloParser_RejectsMalformedJson(string json)
    {
        var parsed = VideoHelloParser.Parse(Encoding.UTF8.GetBytes(json));
        Assert.Equal(VideoHelloParseStatus.InvalidJson, parsed.Status);
        Assert.Null(parsed.Hello);
    }

    [Fact]
    public void Messages_AckOkAckErrorErrorJson()
    {
        using (var doc = JsonDocument.Parse(VideoProtocolMessages.AckOk(1280, 720, 15)))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.Equal("mjpeg", root.GetProperty("codec").GetString());
            Assert.Equal(1280, root.GetProperty("width").GetInt32());
            Assert.Equal(720, root.GetProperty("height").GetInt32());
            Assert.Equal(15, root.GetProperty("fps").GetInt32());
        }
        using (var doc = JsonDocument.Parse(VideoProtocolMessages.AckError("busy", "msg")))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("busy", doc.RootElement.GetProperty("error").GetString());
            Assert.Equal("msg", doc.RootElement.GetProperty("message").GetString());
        }
        using (var doc = JsonDocument.Parse(VideoProtocolMessages.Error("protocol_error", "bad")))
        {
            Assert.Equal("protocol_error", doc.RootElement.GetProperty("error").GetString());
            Assert.Equal("bad", doc.RootElement.GetProperty("message").GetString());
        }
    }

    [Fact]
    public void FramePayload_Parser_ValidAndLimits()
    {
        byte[] jpeg = new byte[200];
        Array.Fill(jpeg, (byte)0xAB);
        byte[] payload = BuildFramePayload(123456UL, 1280, 720, jpeg);

        Assert.True(VideoFrameParser.TryParseFrame(payload, out var frame, out _));
        Assert.NotNull(frame);
        Assert.Equal(123456UL, frame!.PtsMs);
        Assert.Equal(1280, frame.Width);
        Assert.Equal(720, frame.Height);
        Assert.Equal(jpeg, frame.Jpeg);

        byte[] minJpeg = new byte[100];
        Assert.True(VideoFrameParser.TryParseFrame(BuildFramePayload(0, 16, 16, minJpeg), out var minFrame, out _));
        Assert.Equal(100, minFrame!.Jpeg.Length);
        Assert.Equal(16, minFrame.Width);
        Assert.Equal(16, minFrame.Height);
    }

    [Theory]
    [InlineData(15, 720, 200)]
    [InlineData(1921, 720, 200)]
    [InlineData(1280, 15, 200)]
    [InlineData(1280, 1921, 200)]
    [InlineData(1280, 720, 99)]
    [InlineData(1280, 720, 3_000_001)]
    public void FramePayload_RejectsOutOfRangeValues(int width, int height, int jpegLen)
    {
        byte[] payload = BuildFramePayload(1, width, height, new byte[jpegLen]);
        Assert.False(VideoFrameParser.TryParseFrame(payload, out var frame, out string error));
        Assert.Null(frame);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void FramePayload_RejectsLengthMismatchAndShortPayload()
    {
        byte[] payload = BuildFramePayload(1, 320, 240, new byte[200]);
        Assert.False(VideoFrameParser.TryParseFrame(payload.AsSpan(0, payload.Length - 1), out _, out _));
        byte[] longer = new byte[payload.Length + 5];
        payload.CopyTo(longer, 0);
        Assert.False(VideoFrameParser.TryParseFrame(longer, out _, out _));
        Assert.False(VideoFrameParser.TryParseFrame(new byte[15], out _, out _));

        byte[] shorter = payload.AsSpan(0, 16).ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(shorter.AsSpan(12, 4), 200);
        Assert.False(VideoFrameParser.TryParseFrame(shorter, out _, out _));
    }

    [Fact]
    public void VideoFeatures_NegotiationAndHelloAckVideoPort()
    {
        var features = ProtocolFeatures.Negotiate(new[] { "futureFeature", "video", "pcAudio" });
        Assert.Contains("pcAudio", features);
        Assert.Contains("video", features);
        Assert.True(ProtocolFeatures.ContainsVideo(features));
        Assert.True(ProtocolFeatures.ContainsPcAudio(features));
        Assert.Equal(47801, ProtocolFeatures.ComputeVideoPort(47800));
        Assert.Equal(65535, ProtocolFeatures.ComputeVideoPort(65534));
        Assert.Null(ProtocolFeatures.ComputeVideoPort(65535));
        Assert.Null(ProtocolFeatures.ComputeVideoPort(1023));

        byte[] ack = ProtocolMessages.HelloAckOk("MicBridge Virtual Microphone", "PC", "2.0.0", features, videoPort: 47801);
        using (var doc = JsonDocument.Parse(ack))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.Equal("2.0.0", root.GetProperty("version").GetString());
            Assert.Equal(47801, root.GetProperty("videoPort").GetInt32());
            var featureNames = root.GetProperty("features").EnumerateArray().Select(e => e.GetString()).ToArray();
            Assert.Contains("pcAudio", featureNames);
            Assert.Contains("video", featureNames);
        }

        byte[] oldAck = ProtocolMessages.HelloAckOk("MicBridge Virtual Microphone", "PC", null, features: new[] { "pcAudio" });
        using (var oldDoc = JsonDocument.Parse(oldAck))
        {
            var root = oldDoc.RootElement;
            Assert.Equal(AppInfo.Version, root.GetProperty("version").GetString());
            Assert.False(root.TryGetProperty("videoPort", out _));
            var names = root.GetProperty("features").EnumerateArray().Select(e => e.GetString()).ToArray();
            Assert.DoesNotContain("video", names);
        }

        byte[] noFeatures = ProtocolMessages.HelloAckOk("MicBridge Virtual Microphone");
        using (var noDoc = JsonDocument.Parse(noFeatures))
            Assert.False(noDoc.RootElement.TryGetProperty("features", out _));
    }

    private static byte[] BuildFramePayload(ulong pts, int width, int height, byte[] jpeg)
    {
        var payload = new byte[16 + jpeg.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(0, 8), pts);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(8, 2), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(10, 2), (ushort)height);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(12, 4), (uint)jpeg.Length);
        jpeg.CopyTo(payload, 16);
        return payload;
    }
}
