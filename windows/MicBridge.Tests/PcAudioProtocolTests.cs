using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using MicBridge.Core;
using MicBridge.Core.Localization;
using MicBridge.Core.Protocol;

namespace MicBridge.Tests;

public class PcAudioProtocolTests
{
    private static readonly byte[] AudioFields =
        Encoding.UTF8.GetBytes("\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960");

    private static byte[] HelloWithExtra(string extraJson)
    {
        string json = $"{{\"app\":\"MicBridge\",\"version\":\"1.2.0\",\"device\":\"Pixel 8\",{Encoding.UTF8.GetString(AudioFields)},{extraJson}}}";
        return Encoding.UTF8.GetBytes(json);
    }

    [Fact]
    public void AppVersion_Is_1_2_0()
    {
        Assert.Equal("1.2.0", AppInfo.Version);
    }

    [Theory]
    [InlineData(FrameType.Speaker, (byte)9)]
    [InlineData(FrameType.PcAudio, (byte)10)]
    [InlineData(FrameType.SpeakerStatus, (byte)11)]
    public void NewFrameTypes_EncodeAndParseHeader_RoundTrip(FrameType type, byte wireCode)
    {
        Assert.Equal(wireCode, (byte)type);
        var frame = FrameCodec.Encode(type, 123456u, new byte[] { 1 });
        Assert.Equal((byte)type, frame[3]);

        Assert.True(FrameCodec.TryParseHeader(frame.AsSpan(0, 12), out var header, out _));
        Assert.Equal(type, header.Type);
        Assert.Equal(123456u, header.Seq);
        Assert.Equal(1u, header.Length);
    }

    [Fact]
    public async Task NewFrameTypes_ReadFrameAsync_ReadsSpeakerAndPcAudioAndStatus()
    {
        byte[] speaker = FrameCodec.Encode(FrameType.Speaker, 4, new byte[] { 1 });
        byte[] audio = FrameCodec.Encode(FrameType.PcAudio, 5, new byte[1920]);
        byte[] status = FrameCodec.Encode(FrameType.SpeakerStatus, 6, Encoding.UTF8.GetBytes("{\"enabled\":true}"));
        using var stream = new MemoryStream(speaker.Concat(audio).Concat(status).ToArray());

        var f1 = await FrameCodec.ReadFrameAsync(stream, CancellationToken.None);
        var f2 = await FrameCodec.ReadFrameAsync(stream, CancellationToken.None);
        var f3 = await FrameCodec.ReadFrameAsync(stream, CancellationToken.None);

        Assert.Equal(FrameType.Speaker, f1.Header.Type);
        Assert.Equal(new byte[] { 1 }, f1.Payload);
        Assert.Equal(FrameType.PcAudio, f2.Header.Type);
        Assert.Equal(1920, f2.Payload.Length);
        Assert.Equal(FrameType.SpeakerStatus, f3.Header.Type);
        Assert.Equal("{\"enabled\":true}", Encoding.UTF8.GetString(f3.Payload));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(255)]
    public void UnknownFrameTypeAfterExtension_StillRejected(byte type)
    {
        var header = new byte[12];
        header[0] = (byte)'M';
        header[1] = (byte)'B';
        header[2] = 1;
        header[3] = type;
        Assert.False(FrameCodec.TryParseHeader(header, out _, out var error));
        Assert.Equal(Loc.T(L.ProtoUnknownType), error);
    }

    [Fact]
    public void Hello_WithoutFeatures_IsValidAndNotSpecified()
    {
        string json = "{\"app\":\"MicBridge\",\"version\":\"1.2.0\",\"device\":\"Pixel 8\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}";
        var result = HelloParser.Parse(Encoding.UTF8.GetBytes(json), out var info, out _);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.NotNull(info);
        Assert.False(info!.FeaturesSpecified);
        Assert.Empty(info.Features);
    }

    [Fact]
    public void Hello_WithFeatures_ParsesStringsAndIgnoresUnknownOnNegotiation()
    {
        var result = HelloParser.Parse(HelloWithExtra("\"features\":[\"pcAudio\",\"futureFeature\",\"pcAudio\"]"), out var info, out _);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.NotNull(info);
        Assert.True(info!.FeaturesSpecified);
        Assert.Equal(new[] { "pcAudio", "futureFeature", "pcAudio" }, info.Features.ToArray());

        var negotiated = ProtocolFeatures.Negotiate(info.Features);
        Assert.Equal(new[] { "pcAudio" }, negotiated.ToArray());
        Assert.True(ProtocolFeatures.ContainsPcAudio(negotiated));
    }

    [Fact]
    public void Hello_WithEmptyFeaturesArray_IsValidAndSpecified()
    {
        var result = HelloParser.Parse(HelloWithExtra("\"features\":[]"), out var info, out _);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.True(info!.FeaturesSpecified);
        Assert.Empty(info.Features);
        Assert.Empty(ProtocolFeatures.Negotiate(info.Features));
    }

    [Theory]
    [InlineData("\"features\":\"pcAudio\"")]
    [InlineData("\"features\":123")]
    [InlineData("\"features\":{\"0\":\"pcAudio\"}")]
    [InlineData("\"features\":null")]
    [InlineData("\"features\":[\"pcAudio\",123]")]
    [InlineData("\"features\":[\"pcAudio\",null]")]
    [InlineData("\"features\":[\"pcAudio\",[\"pcAudio\"]]")]
    public void Hello_WithInvalidFeatures_ReturnsBadHello(string featuresJson)
    {
        var result = HelloParser.Parse(HelloWithExtra(featuresJson), out var info, out var error);

        Assert.Equal(HelloParseResult.BadHello, result);
        Assert.Null(info);
        Assert.Equal(Loc.T(L.HelloBadFeatures), error);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void ProtocolFeatures_Negotiate_FiltersUnknownAndIsCaseSensitive()
    {
        Assert.Empty(ProtocolFeatures.Negotiate(null));
        Assert.Empty(ProtocolFeatures.Negotiate(Array.Empty<string>()));
        Assert.Empty(ProtocolFeatures.Negotiate(new[] { "other", "PCaudio", "PCAUDIO" }));
        Assert.Equal(new[] { "pcAudio" }, ProtocolFeatures.Negotiate(new[] { "x", "pcAudio" }).ToArray());
        Assert.Equal(new[] { "pcAudio" }, ProtocolFeatures.Negotiate(new[] { "pcAudio", "pcAudio" }).ToArray());
    }

    [Fact]
    public void HelloAckOk_WithoutFeatures_HasNoFeaturesProperty_AndUsesVersion_1_2_0()
    {
        var payload = ProtocolMessages.HelloAckOk("Steam Streaming Microphone", "DESKTOP-ABC");
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;

        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("1.2.0", root.GetProperty("version").GetString());
        Assert.False(root.TryGetProperty("features", out _));
    }

    [Fact]
    public void HelloAckOk_WithFeatures_SerializesNegotiatedArray()
    {
        var payload = ProtocolMessages.HelloAckOk("Steam Streaming Microphone", "DESKTOP-ABC", features: new[] { "pcAudio" });
        using var doc = JsonDocument.Parse(payload);
        var features = doc.RootElement.GetProperty("features");
        Assert.Equal(JsonValueKind.Array, features.ValueKind);
        Assert.Equal(new[] { "pcAudio" }, features.EnumerateArray().Select(e => e.GetString()).ToArray());
        Assert.Equal("1.2.0", doc.RootElement.GetProperty("version").GetString());

        var emptyPayload = ProtocolMessages.HelloAckOk("Steam Streaming Microphone", features: Array.Empty<string>());
        using var emptyDoc = JsonDocument.Parse(emptyPayload);
        Assert.Equal(JsonValueKind.Array, emptyDoc.RootElement.GetProperty("features").ValueKind);
        Assert.Empty(emptyDoc.RootElement.GetProperty("features").EnumerateArray());
    }

    [Theory]
    [InlineData(new byte[] { 0 }, true, false)]
    [InlineData(new byte[] { 1 }, true, true)]
    public void SpeakerCommand_ValidPayload(byte[] payload, bool expectedOk, bool expectedEnabled)
    {
        bool ok = SpeakerCommand.TryParse(payload, out bool enabled);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedEnabled, enabled);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0, 0 })]
    [InlineData(new byte[] { 2 })]
    [InlineData(new byte[] { 255 })]
    public void SpeakerCommand_InvalidPayload_IsRejected(byte[] payload)
    {
        Assert.False(SpeakerCommand.TryParse(payload, out _));
    }

    [Fact]
    public void SpeakerStatus_Disabled_ExactJson()
    {
        Assert.Equal("{\"enabled\":false}", Encoding.UTF8.GetString(ProtocolMessages.SpeakerStatus(false)));
        Assert.Equal("{\"enabled\":true}", Encoding.UTF8.GetString(ProtocolMessages.SpeakerStatus(true)));
    }

    [Fact]
    public void SpeakerStatus_Error_ContainsErrorAndMessage()
    {
        byte[] payload = ProtocolMessages.SpeakerStatus(false, "pc_audio_unavailable", Loc.T(L.PcAudioUnavailableMessage));
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;

        Assert.False(root.GetProperty("enabled").GetBoolean());
        Assert.Equal("pc_audio_unavailable", root.GetProperty("error").GetString());
        Assert.Equal(Loc.T(L.PcAudioUnavailableMessage), root.GetProperty("message").GetString());
        Assert.True(payload.Length <= ProtocolConstants.SpeakerStatusMaxPayloadLength);
    }

    [Fact]
    public void SpeakerStatus_Error_FitsLimitInAllLanguages()
    {
        foreach (string lang in Loc.SupportedLanguages)
        {
            string message = Loc.TFor(lang, L.PcAudioUnavailableMessage);
            byte[] payload = ProtocolMessages.SpeakerStatus(false, "pc_audio_unavailable", message);
            Assert.True(payload.Length <= ProtocolConstants.SpeakerStatusMaxPayloadLength, $"{lang}: {payload.Length} байт");
            using var doc = JsonDocument.Parse(payload);
            Assert.Equal(message, doc.RootElement.GetProperty("message").GetString());
        }
    }

    [Fact]
    public void SpeakerStatus_LongMessage_IsTruncatedTo1024BytesAndStaysValidJson()
    {
        string longMessage = new string('Ж', 900);
        byte[] payload = ProtocolMessages.SpeakerStatus(false, "pc_audio_unavailable", longMessage);

        Assert.True(payload.Length <= ProtocolConstants.SpeakerStatusMaxPayloadLength, $"payload={payload.Length}");
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("enabled").GetBoolean());
        Assert.Equal("pc_audio_unavailable", root.GetProperty("error").GetString());
        string message = root.GetProperty("message").GetString() ?? string.Empty;
        Assert.NotEmpty(message);
        Assert.True(message.Length < longMessage.Length);
        Assert.All(message, ch => Assert.Equal('Ж', ch));
    }
}
