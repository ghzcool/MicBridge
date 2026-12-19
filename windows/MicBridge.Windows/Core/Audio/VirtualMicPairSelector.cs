namespace MicBridge.Core.Audio;

public enum VirtualMicKind
{
    /// <summary>Встроенный драйвер UnitraMic (Unitra Virtual Audio Cable), отображается как «MicBridge Virtual Microphone».</summary>
    MicBridgeVirtualMicrophone,
    /// <summary>Резерв: Steam Streaming Microphone.</summary>
    SteamStreamingMicrophone,
    /// <summary>Резерв: VB-Audio Virtual Cable.</summary>
    VbAudioVirtualCable,
}

public sealed record AudioEndpointInfo(string Id, string FriendlyName);

public sealed record VirtualMicPair(
    string DisplayName,
    string RenderDeviceName,
    string RenderDeviceId,
    string CaptureDeviceName,
    string CaptureDeviceId,
    VirtualMicKind Kind)
{
    public bool IsBuiltIn => Kind == VirtualMicKind.MicBridgeVirtualMicrophone;
    public bool IsSteam => Kind == VirtualMicKind.SteamStreamingMicrophone;
    public bool IsVbCable => Kind == VirtualMicKind.VbAudioVirtualCable;
}

/// <summary>
/// Чистый выбор пары виртуального микрофона по спискам устройств (без зависимости от NAudio и железа):
/// приоритет MicBridge Virtual Microphone (UnitraMic) → Steam Streaming Microphone → VB-Audio Virtual Cable.
/// </summary>
public static class VirtualMicPairSelector
{
    public const string MicBridgeDisplayName = "MicBridge Virtual Microphone";
    public const string SteamDisplayName = "Steam Streaming Microphone";
    public const string VbCableDisplayName = "VB-Audio Virtual Cable";

    /// <summary>
    /// Фактическое имя рендер- и capture-устройств встроенного драйвера UnitraMic в MMDevice
    /// («Speakers (Unitra Virtual Audio Cable)» и «Microphone Array (Unitra Virtual Audio Cable)»).
    /// Списки рендер- и capture-устройств разные, поэтому используется один общий токен.
    /// </summary>
    public const string UnitraCableToken = "Unitra Virtual Audio Cable";

    /// <summary>Дополнительные (прежние) имена пары UnitraMic, если встречаются в системе.</summary>
    public const string UnitraRenderToken = "Unitra Speaker";
    public const string UnitraCaptureToken = "Unitra Microphone";

    /// <summary>Алиасы будущего переименования встроенной пары (если обе точки с такими именами есть).</summary>
    public const string AliasRenderToken = "MicBridge Virtual Speaker";
    public const string AliasCaptureToken = "MicBridge Virtual Microphone";

    public const string RenderDevicePrefix = "Speakers (";
    public const string CaptureDevicePrefix = "Microphone (";
    public const string VbInputToken = "CABLE Input";
    public const string VbOutputToken = "CABLE Output";

    public static VirtualMicPair? Select(IEnumerable<AudioEndpointInfo>? renderDevices, IEnumerable<AudioEndpointInfo>? captureDevices)
    {
        var renders = (renderDevices ?? Enumerable.Empty<AudioEndpointInfo>()).Where(d => d != null).ToList();
        var captures = (captureDevices ?? Enumerable.Empty<AudioEndpointInfo>()).Where(d => d != null).ToList();

        // 1. MicBridge Virtual Microphone: сначала фактическая пара Unitra Virtual Audio Cable,
        //    затем прежние имена Unitra Speaker/Unitra Microphone и алиасы переименования (обе точки обязательны).
        var builtIn = SelectScheme(renders, captures, UnitraCableToken, UnitraCableToken, tokenMatch: true, RenderDevicePrefix, CaptureDevicePrefix)
                      ?? SelectScheme(renders, captures, UnitraRenderToken, UnitraCaptureToken, tokenMatch: true, RenderDevicePrefix, CaptureDevicePrefix)
                      ?? SelectScheme(renders, captures, AliasRenderToken, AliasCaptureToken, tokenMatch: true, RenderDevicePrefix, CaptureDevicePrefix);
        if (builtIn != null)
        {
            return new VirtualMicPair(
                MicBridgeDisplayName,
                builtIn.Value.Render.FriendlyName, builtIn.Value.Render.Id,
                builtIn.Value.Capture.FriendlyName, builtIn.Value.Capture.Id,
                VirtualMicKind.MicBridgeVirtualMicrophone);
        }

        // 2. Steam Streaming Microphone (резерв).
        var steam = SelectScheme(renders, captures, SteamDisplayName, SteamDisplayName, tokenMatch: false, RenderDevicePrefix, CaptureDevicePrefix);
        if (steam != null)
        {
            return new VirtualMicPair(
                SteamDisplayName,
                steam.Value.Render.FriendlyName, steam.Value.Render.Id,
                steam.Value.Capture.FriendlyName, steam.Value.Capture.Id,
                VirtualMicKind.SteamStreamingMicrophone);
        }

        // 3. VB-Audio Virtual Cable (резерв).
        var vb = SelectScheme(renders, captures, VbInputToken, VbOutputToken, tokenMatch: false, VbInputToken, VbOutputToken);
        if (vb != null)
        {
            return new VirtualMicPair(
                VbCableDisplayName,
                vb.Value.Render.FriendlyName, vb.Value.Render.Id,
                vb.Value.Capture.FriendlyName, vb.Value.Capture.Id,
                VirtualMicKind.VbAudioVirtualCable);
        }

        return null;
    }

    private static (AudioEndpointInfo Render, AudioEndpointInfo Capture)? SelectScheme(
        IReadOnlyList<AudioEndpointInfo> renders,
        IReadOnlyList<AudioEndpointInfo> captures,
        string renderToken,
        string captureToken,
        bool tokenMatch,
        string renderPreferredPrefix,
        string capturePreferredPrefix)
    {
        var render = Pick(renders, renderToken, tokenMatch, renderPreferredPrefix);
        if (render == null)
            return null;
        var capture = Pick(captures, captureToken, tokenMatch, capturePreferredPrefix);
        if (capture == null)
            return null;
        return (render, capture);
    }

    private static AudioEndpointInfo? Pick(IReadOnlyList<AudioEndpointInfo> devices, string token, bool tokenMatch, string preferredPrefix)
    {
        AudioEndpointInfo? fallback = null;
        foreach (var d in devices)
        {
            string name = d.FriendlyName ?? string.Empty;
            bool match = tokenMatch
                ? ContainsDeviceToken(name, token)
                : name.Contains(token, StringComparison.OrdinalIgnoreCase);
            if (!match)
                continue;

            if (name.StartsWith(preferredPrefix, StringComparison.OrdinalIgnoreCase))
                return d;
            fallback ??= d;
        }
        return fallback;
    }

    /// <summary>
    /// Вхождение имени устройства как отдельного фрагмента: без учёта регистра, но с границами слова
    /// (например, «Unitra Speaker» не совпадает с «Unitra Speakerphone», а
    /// «Unitra Virtual Audio Cable» — с «Unitra Virtual Audio Cables»).
    /// </summary>
    public static bool ContainsDeviceToken(string? name, string token)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(token))
            return false;

        int start = 0;
        while (start < name.Length)
        {
            int idx = name.IndexOf(token, start, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return false;

            int before = idx - 1;
            int after = idx + token.Length;
            bool beforeOk = before < 0 || !char.IsLetterOrDigit(name[before]);
            bool afterOk = after >= name.Length || !char.IsLetterOrDigit(name[after]);
            if (beforeOk && afterOk)
                return true;

            start = idx + 1;
        }
        return false;
    }
}
