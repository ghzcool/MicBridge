using System.Text;
using System.Text.Json;
using MicBridge.Core.Protocol;

namespace MicBridge.Tests;

public class HelloTests
{
    private const string ValidHello =
        "{\"app\":\"MicBridge\",\"version\":\"1.0.0\",\"device\":\"Pixel 8\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}";

    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Parse_ValidHello_ReturnsOk()
    {
        var result = HelloParser.Parse(Utf8(ValidHello), out var info, out var error);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.NotNull(info);
        Assert.Equal("MicBridge", info!.App);
        Assert.Equal("1.0.0", info.Version);
        Assert.Equal("Pixel 8", info.Device);
        Assert.Equal(48000, info.SampleRate);
        Assert.Equal(1, info.Channels);
        Assert.Equal(16, info.Bits);
        Assert.Equal(960, info.FrameSamples);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void Parse_EmptyDeviceAndMissingStringFields_IsAccepted()
    {
        var json = "{\"device\":\"\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}";
        var result = HelloParser.Parse(Utf8(json), out var info, out _);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.Equal(string.Empty, info!.Device);
        Assert.Equal(string.Empty, info.App);
    }

    [Fact]
    public void Parse_DeviceIsTruncatedTo64Chars_AndControlCharsRemoved()
    {
        string longName = "Телефон\u0001\n" + new string('X', 100);
        string json = $"{{\"app\":\"MicBridge\",\"version\":\"1\",\"device\":\"{longName.Replace("\n", "\\n").Replace("\u0001", "\\u0001")}\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}}";

        var result = HelloParser.Parse(Utf8(json), out var info, out _);

        Assert.Equal(HelloParseResult.Ok, result);
        Assert.Equal(64, info!.Device.Length);
        Assert.DoesNotContain('\u0001', info.Device);
        Assert.DoesNotContain('\n', info.Device);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"app\":")]
    public void Parse_MalformedJson_ReturnsBadHello(string payload)
    {
        var result = HelloParser.Parse(Utf8(payload), out var info, out var error);
        Assert.Equal(HelloParseResult.BadHello, result);
        Assert.Null(info);
        Assert.NotEqual(string.Empty, error);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"hello\"")]
    [InlineData("42")]
    public void Parse_NonObjectJson_ReturnsBadHello(string payload)
    {
        Assert.Equal(HelloParseResult.BadHello, HelloParser.Parse(Utf8(payload), out _, out _));
    }

    [Theory]
    [InlineData("\"48000\"")]
    [InlineData("48000.5")]
    [InlineData("null")]
    [InlineData("true")]
    public void Parse_NonIntegerAudioField_ReturnsBadHello(string sampleRateValue)
    {
        var json = $"{{\"app\":\"MicBridge\",\"version\":\"1\",\"device\":\"X\",\"sampleRate\":{sampleRateValue},\"channels\":1,\"bits\":16,\"frameSamples\":960}}";
        Assert.Equal(HelloParseResult.BadHello, HelloParser.Parse(Utf8(json), out _, out _));
    }

    [Theory]
    [InlineData("\"sampleRate\"")]
    [InlineData("\"channels\"")]
    [InlineData("\"bits\"")]
    [InlineData("\"frameSamples\"")]
    public void Parse_MissingAudioField_ReturnsBadHello(string field)
    {
        var json = "{\"app\":\"MicBridge\",\"version\":\"1\",\"device\":\"X\",\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}";
        var doc = JsonDocument.Parse(json);
        var dict = doc.RootElement.EnumerateObject().Where(p => p.Name != field.Trim('"')).ToDictionary(p => p.Name, p => p.Value.GetRawText());
        string rebuilt = "{" + string.Join(",", dict.Select(kv => $"\"{kv.Key}\":{kv.Value}")) + "}";

        Assert.Equal(HelloParseResult.BadHello, HelloParser.Parse(Utf8(rebuilt), out _, out _));
    }

    [Fact]
    public void Parse_NonStringDevice_ReturnsBadHello()
    {
        var json = "{\"app\":\"MicBridge\",\"version\":\"1\",\"device\":123,\"sampleRate\":48000,\"channels\":1,\"bits\":16,\"frameSamples\":960}";
        Assert.Equal(HelloParseResult.BadHello, HelloParser.Parse(Utf8(json), out _, out _));
    }

    [Theory]
    [InlineData(44100, 1, 16, 960)]
    [InlineData(48000, 2, 16, 960)]
    [InlineData(48000, 1, 24, 960)]
    [InlineData(48000, 1, 16, 480)]
    public void Parse_WrongAudioParameters_ReturnsUnsupportedAudio(int rate, int channels, int bits, int frameSamples)
    {
        var json = $"{{\"app\":\"MicBridge\",\"version\":\"1.0.0\",\"device\":\"Pixel 8\",\"sampleRate\":{rate},\"channels\":{channels},\"bits\":{bits},\"frameSamples\":{frameSamples}}}";
        var result = HelloParser.Parse(Utf8(json), out var info, out var error);
        Assert.Equal(HelloParseResult.UnsupportedAudio, result);
        Assert.Null(info);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void HelloAckOk_ContainsAllProtocolFields()
    {
        var payload = ProtocolMessages.HelloAckOk("Steam Streaming Microphone", "DESKTOP-ABC", "1.0.0");
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;

        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("MicBridge", root.GetProperty("server").GetString());
        Assert.Equal("1.0.0", root.GetProperty("version").GetString());
        Assert.Equal("DESKTOP-ABC", root.GetProperty("name").GetString());
        Assert.Equal("Steam Streaming Microphone", root.GetProperty("virtualMic").GetString());
        Assert.Equal(48000, root.GetProperty("sampleRate").GetInt32());
        Assert.Equal(1, root.GetProperty("channels").GetInt32());
        Assert.Equal(16, root.GetProperty("bits").GetInt32());
        Assert.Equal(960, root.GetProperty("frameSamples").GetInt32());
    }

    [Fact]
    public void HelloAckError_ContainsOkFalseAndError()
    {
        var payload = ProtocolMessages.HelloAckError("busy", "К серверу уже подключён другой телефон");
        string text = Encoding.UTF8.GetString(payload);
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;

        Assert.False(root.GetProperty("ok").GetBoolean());
        Assert.Equal("busy", root.GetProperty("error").GetString());
        Assert.Equal("К серверу уже подключён другой телефон", root.GetProperty("message").GetString());
        Assert.Contains("К серверу", text); // кириллица не экранируется в \uXXXX
    }

    [Fact]
    public void Error_ContainsErrorAndMessage()
    {
        var payload = ProtocolMessages.Error("protocol_error", "Unsupported protocol version");
        using var doc = JsonDocument.Parse(payload);
        Assert.Equal("protocol_error", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal("Unsupported protocol version", doc.RootElement.GetProperty("message").GetString());
        Assert.False(doc.RootElement.TryGetProperty("ok", out _));
    }
}
