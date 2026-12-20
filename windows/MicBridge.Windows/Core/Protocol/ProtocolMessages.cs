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
    int FrameSamples,
    IReadOnlyList<string> Features,
    bool FeaturesSpecified);

/// <summary>Согласование возможностей (features) в рукопожатии. Сервер поддерживает pcAudio.</summary>
public static class ProtocolFeatures
{
    public const string PcAudio = "pcAudio";
    public const string Video = "video";

    public static readonly IReadOnlyList<string> ServerSupported = new[] { PcAudio, Video };

    /// <summary>Пересечение запрошенных клиентом и поддерживаемых сервером возможностей (без дублей, в порядке сервера).</summary>
    public static IReadOnlyList<string> Negotiate(IEnumerable<string>? requested)
    {
        var result = new List<string>();
        if (requested == null)
            return result;
        foreach (string supported in ServerSupported)
        {
            foreach (string item in requested)
            {
                if (string.Equals(item, supported, StringComparison.Ordinal))
                {
                    result.Add(supported);
                    break;
                }
            }
        }
        return result;
    }

    public static bool ContainsPcAudio(IEnumerable<string>? features) =>
        features != null && features.Any(f => string.Equals(f, PcAudio, StringComparison.Ordinal));

    public static bool ContainsVideo(IEnumerable<string>? features) =>
        features != null && features.Any(f => string.Equals(f, Video, StringComparison.Ordinal));

    /// <summary>Видеопорт = audioPort + 1, если он не выходит за 65535; иначе null (видео недоступно).</summary>
    public static int? ComputeVideoPort(int audioPort) =>
        audioPort >= AppInfo.MinPort && audioPort < AppInfo.MaxPort ? audioPort + 1 : null;
}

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

            // features — необязательный массив строк; если поле есть, но это не массив строк → bad_hello
            var features = new List<string>();
            bool featuresSpecified = false;
            if (root.TryGetProperty("features", out var featuresProp))
            {
                featuresSpecified = true;
                if (featuresProp.ValueKind != JsonValueKind.Array)
                {
                    errorMessage = Loc.T(L.HelloBadFeatures);
                    return HelloParseResult.BadHello;
                }
                foreach (var item in featuresProp.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        errorMessage = Loc.T(L.HelloBadFeatures);
                        return HelloParseResult.BadHello;
                    }
                    features.Add(item.GetString() ?? string.Empty);
                }
            }

            if (sampleRate != ProtocolConstants.SampleRate ||
                channels != ProtocolConstants.Channels ||
                bits != ProtocolConstants.Bits ||
                frameSamples != ProtocolConstants.FrameSamples)
            {
                errorMessage = Loc.T(L.HelloUnsupportedAudio);
                return HelloParseResult.UnsupportedAudio;
            }

            info = new HelloInfo(app, version, SanitizeDevice(device), sampleRate, channels, bits, frameSamples, features, featuresSpecified);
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

    /// <summary>
    /// HELLO_ACK ok:true. features = null — поле features отсутствует в ответе (старый клиент без features);
    /// непустой или пустой список — поле features с согласованными возможностями.
    /// </summary>
    public static byte[] HelloAckOk(string virtualMic, string? machineName = null, string? appVersion = null, IReadOnlyList<string>? features = null, int? videoPort = null)
    {
        if (videoPort.HasValue)
        {
            var messageWithVideo = new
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
                features,
                videoPort = videoPort.Value,
            };
            return JsonSerializer.SerializeToUtf8Bytes(messageWithVideo, JsonOptions);
        }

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
            features,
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

    /// <summary>
    /// SPEAKER_STATUS (type 11): {"enabled":true} / {"enabled":false} /
    /// {"enabled":false,"error":"pc_audio_unavailable","message":"..."} (не более 1024 байт).
    /// </summary>
    public static byte[] SpeakerStatus(bool enabled, string? error = null, string? message = null)
    {
        if (!enabled && !string.IsNullOrEmpty(error))
        {
            if (!string.IsNullOrEmpty(message))
            {
                byte[] withMessage = JsonSerializer.SerializeToUtf8Bytes(new { enabled = false, error, message }, JsonOptions);
                if (withMessage.Length <= ProtocolConstants.SpeakerStatusMaxPayloadLength)
                    return withMessage;

                string fitted = FitSpeakerStatusMessage(error, message);
                return JsonSerializer.SerializeToUtf8Bytes(new { enabled = false, error, message = fitted }, JsonOptions);
            }
            return JsonSerializer.SerializeToUtf8Bytes(new { enabled = false, error }, JsonOptions);
        }

        return JsonSerializer.SerializeToUtf8Bytes(new { enabled }, JsonOptions);
    }

    private static string FitSpeakerStatusMessage(string error, string message)
    {
        string candidate = message;
        while (candidate.Length > 0)
        {
            byte[] test = JsonSerializer.SerializeToUtf8Bytes(new { enabled = false, error, message = candidate }, JsonOptions);
            if (test.Length <= ProtocolConstants.SpeakerStatusMaxPayloadLength)
                return candidate;

            int excess = test.Length - ProtocolConstants.SpeakerStatusMaxPayloadLength;
            int step = Math.Max(1, excess / 2 + 1);
            int newLength = Math.Max(0, candidate.Length - step);
            if (newLength > 0 && char.IsHighSurrogate(candidate[newLength - 1]))
                newLength--;
            candidate = candidate.Substring(0, newLength);
        }
        return string.Empty;
    }
}

/// <summary>Разбор полезной нагрузки кадра SPEAKER (type 9): ровно 1 байт 0x00/0x01.</summary>
public static class SpeakerCommand
{
    public static bool TryParse(ReadOnlySpan<byte> payload, out bool enabled)
    {
        enabled = false;
        if (payload.Length != ProtocolConstants.SpeakerPayloadLength)
            return false;
        if (payload[0] != 0 && payload[0] != 1)
            return false;
        enabled = payload[0] == 1;
        return true;
    }
}
