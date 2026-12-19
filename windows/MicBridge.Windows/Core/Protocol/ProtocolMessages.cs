using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MicBridge.Core.Localization;

namespace MicBridge.Core.Protocol;

public sealed record HelloInfo(
    string App,
    string Version,
    string Device,
    int SampleRate,
    int Channels,
    int Bits,
    int FrameSamples);

public enum HelloParseResult
{
    Ok,
    BadHello,
    UnsupportedAudio,
}

public static class HelloParser
{
    public const int MaxDeviceLength = 64;

    public static HelloParseResult Parse(byte[] payload, out HelloInfo? info, out string errorMessage)
    {
        info = null;
        errorMessage = string.Empty;

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(payload, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
            });
        }
        catch (JsonException)
        {
            errorMessage = Loc.T(L.HelloBadJson);
            return HelloParseResult.BadHello;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                errorMessage = Loc.T(L.HelloNotObject);
                return HelloParseResult.BadHello;
            }

            if (!TryGetString(root, "app", out string app) ||
                !TryGetString(root, "version", out string version) ||
                !TryGetString(root, "device", out string device))
            {
                errorMessage = Loc.T(L.HelloBadStringFields);
                return HelloParseResult.BadHello;
            }

            if (!TryGetInt(root, "sampleRate", out int sampleRate) ||
                !TryGetInt(root, "channels", out int channels) ||
                !TryGetInt(root, "bits", out int bits) ||
                !TryGetInt(root, "frameSamples", out int frameSamples))
            {
                errorMessage = Loc.T(L.HelloMissingAudioFields);
                return HelloParseResult.BadHello;
            }

            if (sampleRate != ProtocolConstants.SampleRate ||
                channels != ProtocolConstants.Channels ||
                bits != ProtocolConstants.Bits ||
                frameSamples != ProtocolConstants.FrameSamples)
            {
                errorMessage = Loc.T(L.HelloUnsupportedAudio);
                return HelloParseResult.UnsupportedAudio;
            }

            info = new HelloInfo(app, version, SanitizeDevice(device), sampleRate, channels, bits, frameSamples);
            return HelloParseResult.Ok;
        }
    }

    private static bool TryGetString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var prop))
            return true; // отсутствующие необязательные строковые поля допустимы
        if (prop.ValueKind != JsonValueKind.String)
            return false;
        value = prop.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryGetInt(JsonElement root, string name, out int value)
    {
        value = 0;
        if (!root.TryGetProperty(name, out var prop))
            return false;
        if (prop.ValueKind != JsonValueKind.Number)
            return false;
        return prop.TryGetInt32(out value);
    }

    /// <summary>Обрезает имя устройства до 64 символов и убирает управляющие символы.</summary>
    public static string SanitizeDevice(string device)
    {
        if (string.IsNullOrEmpty(device))
            return string.Empty;

        var chars = new char[Math.Min(device.Length, MaxDeviceLength)];
        for (int i = 0; i < chars.Length; i++)
        {
            char c = device[i];
            chars[i] = char.IsControl(c) ? ' ' : c;
        }
        return new string(chars).Trim();
    }
}

public static class ProtocolMessages
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static byte[] HelloAckOk(string virtualMic, string? machineName = null, string? appVersion = null)
    {
        var message = new
        {
            ok = true,
            server = AppInfo.Name,
            version = appVersion ?? AppInfo.Version,
            name = machineName ?? Environment.MachineName,
            virtualMic,
            sampleRate = ProtocolConstants.SampleRate,
            channels = ProtocolConstants.Channels,
            bits = ProtocolConstants.Bits,
            frameSamples = ProtocolConstants.FrameSamples,
        };
        return JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
    }

    public static byte[] HelloAckError(string error, string message)
    {
        var payload = new { ok = false, error, message };
        return JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
    }

    public static byte[] Error(string error, string message)
    {
        var payload = new { error, message };
        return JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
    }
}
