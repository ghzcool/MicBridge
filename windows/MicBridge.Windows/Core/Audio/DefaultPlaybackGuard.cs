using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace MicBridge.Core.Audio;

public enum DefaultPlaybackAction
{
    NoChange,
    Redirect,
    NoCandidate,
}

public sealed record DefaultPlaybackDecision(DefaultPlaybackAction Action, AudioEndpointInfo? Target, string? DefaultDeviceName);

public sealed record DefaultPlaybackResult(
    bool Changed,
    DefaultPlaybackAction Action,
    string? OldDefaultName,
    string? NewDefaultName,
    string? Error);

/// <summary>
/// Чистая классификация render-устройств для защиты от цифрового эха:
/// виртуальный микрофонный рендер (Unitra/Steam Mic/CABLE Input) нельзя использовать как источник loopback «Звука на телефон».
/// </summary>
public static class DefaultPlaybackClassifier
{
    private static readonly string[] VirtualMicRenderTokens =
    {
        "Unitra Virtual Audio Cable",
        "Unitra Speaker",
        "MicBridge Virtual Speaker",
        "Steam Streaming Microphone",
        "CABLE Input",
    };

    private static readonly string[] VirtualRenderKeywords =
    {
        "Unitra",
        "Steam Streaming",
        "CABLE",
        "VB-Audio",
        "VoiceMeeter",
        "Virtual",
        "Oculus",
    };

    /// <summary>true для render-устройства, которое является выходом виртуального микрофона (его loopback содержит голос телефона).</summary>
    public static bool IsVirtualMicRender(string? friendlyName) => ContainsAny(friendlyName, VirtualMicRenderTokens);

    /// <summary>true для любого виртуального render-устройства (микрофон, динамик Steam, CABLE, VoiceMeeter, Oculus и т. п.).</summary>
    public static bool IsVirtualRender(string? friendlyName) => ContainsAny(friendlyName, VirtualRenderKeywords);

    /// <summary>true для физического render-устройства, пригодного как запасной выход по умолчанию.</summary>
    public static bool IsPhysicalRenderCandidate(string? friendlyName) =>
        !string.IsNullOrWhiteSpace(friendlyName) && !IsVirtualRender(friendlyName);

    /// <summary>
    /// Оценка физического кандидата: предпочитаем обычный HDA/HDMI-вывод (NVIDIA High Definition Audio, Realtek и т. п.),
    /// а не S/PDIF/оптический выход. Виртуальные устройства исключаются.
    /// </summary>
    public static int ScorePhysicalCandidate(string? friendlyName)
    {
        if (!IsPhysicalRenderCandidate(friendlyName))
            return int.MinValue;

        string name = friendlyName!;
        int score = 0;
        bool digital = ContainsAny(name, new[] { "S/PDIF", "Digital Audio", "Optical" });
        if (!digital)
            score += 4;
        else
            score -= 4;
        if (name.Contains("High Definition Audio", StringComparison.OrdinalIgnoreCase))
            score += 2;
        if (ContainsAny(name, new[] { "Realtek", "USB Audio", "Headphones", "Speakers" }))
            score += 1;
        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) &&
            name.Contains("High Definition Audio", StringComparison.OrdinalIgnoreCase))
            score += 1;
        return score;
    }

    /// <summary>Выбирает лучшего физического кандидата; порядок кандидатов сохраняется при равной оценке.</summary>
    public static AudioEndpointInfo? PickBestPhysicalCandidate(IEnumerable<AudioEndpointInfo>? renders)
    {
        if (renders == null)
            return null;
        AudioEndpointInfo? best = null;
        int bestScore = int.MinValue;
        foreach (var render in renders)
        {
            if (render == null)
                continue;
            int score = ScorePhysicalCandidate(render.FriendlyName);
            if (score == int.MinValue)
                continue;
            if (score > bestScore)
            {
                best = render;
                bestScore = score;
            }
        }
        return best;
    }

    /// <summary>
    /// Решение по текущему устройству воспроизведения по умолчанию:
    /// если это виртуальный микрофонный рендер — выбрать физического кандидата; иначе ничего не менять.
    /// </summary>
    public static DefaultPlaybackDecision Decide(string? currentDefaultName, IEnumerable<AudioEndpointInfo>? renders)
    {
        if (!IsVirtualMicRender(currentDefaultName))
            return new DefaultPlaybackDecision(DefaultPlaybackAction.NoChange, null, currentDefaultName);

        var target = PickBestPhysicalCandidate(renders);
        if (target == null)
            return new DefaultPlaybackDecision(DefaultPlaybackAction.NoCandidate, null, currentDefaultName);

        return new DefaultPlaybackDecision(DefaultPlaybackAction.Redirect, target, currentDefaultName);
    }

    private static bool ContainsAny(string? name, string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        foreach (string token in tokens)
        {
            if (name.Contains(token, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Переключает устройство воспроизведения по умолчанию с виртуального микрофонного рендера на физическое
/// (роли eConsole/eMultimedia/eCommunications) через IPolicyConfig. Capture-устройства по умолчанию не меняются.
/// </summary>
public static class DefaultPlaybackGuard
{
    public static DefaultPlaybackResult EnsurePhysicalDefault(string context)
    {
        MMDeviceEnumerator? enumerator = null;
        MMDevice? current = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            current = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            string oldName = SafeName(current);
            var renders = EnumerateRenders(enumerator);
            var decision = DefaultPlaybackClassifier.Decide(oldName, renders);

            if (decision.Action == DefaultPlaybackAction.NoChange)
                return new DefaultPlaybackResult(false, decision.Action, oldName, oldName, null);

            if (decision.Action == DefaultPlaybackAction.NoCandidate || decision.Target == null)
            {
                AppLog.Warn($"Защита от цифрового эха ({context}): «{oldName}» является виртуальным микрофоном, но физический кандидат не найден");
                return new DefaultPlaybackResult(false, DefaultPlaybackAction.NoCandidate, oldName, null, "no physical playback candidate");
            }

            string targetName = decision.Target.FriendlyName;
            string targetId = decision.Target.Id;
            AppLog.Info($"Защита от цифрового эха ({context}): устройство по умолчанию «{oldName}» является виртуальным микрофоном; переключаю на «{targetName}»");

            int succeeded = 0;
            int lastHr = 0;
            IPolicyConfig? policy = null;
            try
            {
                policy = (IPolicyConfig)new PolicyConfigClient();
                for (int role = 0; role <= 2; role++)
                {
                    int hr = policy.SetDefaultEndpoint(targetId, role);
                    if (hr == 0)
                    {
                        succeeded++;
                    }
                    else
                    {
                        lastHr = hr;
                        AppLog.Warn($"IPolicyConfig.SetDefaultEndpoint(role={role}) вернул 0x{hr:X8} для «{targetName}»");
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Не удалось переключить устройство воспроизведения по умолчанию через IPolicyConfig: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                if (policy != null)
                {
                    try { Marshal.FinalReleaseComObject(policy); } catch { }
                }
            }

            string newName = oldName;
            try
            {
                using var fresh = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                newName = SafeName(fresh);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Не удалось перечитать устройство воспроизведения по умолчанию: {ex.Message}");
            }

            bool changed = !string.Equals(oldName, newName, StringComparison.Ordinal);
            if (changed && !DefaultPlaybackClassifier.IsVirtualMicRender(newName))
            {
                AppLog.Info($"Устройство воспроизведения по умолчанию переключено: «{oldName}» → «{newName}»");
                return new DefaultPlaybackResult(true, DefaultPlaybackAction.Redirect, oldName, newName, null);
            }

            string? error = succeeded == 0 ? $"SetDefaultEndpoint failed (0x{lastHr:X8})" : null;
            if (!DefaultPlaybackClassifier.IsVirtualMicRender(newName))
                AppLog.Info($"Устройство воспроизведения по умолчанию: «{newName}»");
            else
                AppLog.Warn($"Устройство воспроизведения по умолчанию осталось «{newName}»; захват звука ПК выберет физический кандидат напрямую");
            return new DefaultPlaybackResult(false, DefaultPlaybackAction.Redirect, oldName, newName, error);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Защита от цифрового эха ({context}): ошибка проверки устройства по умолчанию: {ex.GetType().Name}: {ex.Message}");
            return new DefaultPlaybackResult(false, DefaultPlaybackAction.NoChange, null, null, ex.Message);
        }
        finally
        {
            try { current?.Dispose(); } catch { }
            try { enumerator?.Dispose(); } catch { }
        }
    }

    private static List<AudioEndpointInfo> EnumerateRenders(MMDeviceEnumerator enumerator)
    {
        var result = new List<AudioEndpointInfo>();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        try
        {
            foreach (var device in devices)
            {
                try
                {
                    string name = SafeName(device);
                    string id = string.Empty;
                    try { id = device.ID ?? string.Empty; } catch { }
                    if (id.Length > 0)
                        result.Add(new AudioEndpointInfo(id, name));
                }
                finally
                {
                    try { device.Dispose(); } catch { }
                }
            }
        }
        finally
        {
            (devices as IDisposable)?.Dispose();
        }
        return result;
    }

    private static string SafeName(MMDevice device)
    {
        try { return device.FriendlyName ?? string.Empty; }
        catch { return string.Empty; }
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient
    {
    }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr f);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out IntPtr f);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr a, IntPtr b);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, out long a, out long c);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string p, ref long a);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, out IntPtr m);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string p, IntPtr m);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, out IntPtr v);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool b, IntPtr k, IntPtr v);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string p, int r);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string p, [MarshalAs(UnmanagedType.Bool)] bool v);
    }
}

public enum PcAudioSelectionKind
{
    Default,
    Candidate,
    EnvNotFound,
    DefaultUnavailable,
    NoPhysicalCandidate,
}

public sealed record PcAudioSelectionDecision(PcAudioSelectionKind Kind, string? DeviceId, string? DeviceName);

/// <summary>
/// Чистый выбор устройства для loopback «Звука на телефон»:
/// при MICBRIDGE_PC_AUDIO_DEVICE — первое активное render-устройство с подстрокой имени;
/// иначе — устройство по умолчанию, а если оно является виртуальным микрофонным рендером — лучший физический кандидат.
/// </summary>
public static class PcAudioDeviceSelector
{
    public static PcAudioSelectionDecision Select(
        string? wantedDeviceSubstring,
        AudioEndpointInfo? defaultRender,
        IEnumerable<AudioEndpointInfo>? activeRenders)
    {
        var renders = (activeRenders ?? Enumerable.Empty<AudioEndpointInfo>()).Where(r => r != null).ToList();
        string? wanted = wantedDeviceSubstring?.Trim();
        if (!string.IsNullOrEmpty(wanted))
        {
            foreach (var render in renders)
            {
                if ((render.FriendlyName ?? string.Empty).Contains(wanted, StringComparison.OrdinalIgnoreCase))
                    return new PcAudioSelectionDecision(PcAudioSelectionKind.Candidate, render.Id, render.FriendlyName);
            }
            return new PcAudioSelectionDecision(PcAudioSelectionKind.EnvNotFound, null, null);
        }

        if (defaultRender == null)
            return new PcAudioSelectionDecision(PcAudioSelectionKind.DefaultUnavailable, null, null);

        if (DefaultPlaybackClassifier.IsVirtualMicRender(defaultRender.FriendlyName))
        {
            var physical = DefaultPlaybackClassifier.PickBestPhysicalCandidate(renders);
            if (physical == null)
                return new PcAudioSelectionDecision(PcAudioSelectionKind.NoPhysicalCandidate, null, null);
            return new PcAudioSelectionDecision(PcAudioSelectionKind.Candidate, physical.Id, physical.FriendlyName);
        }

        return new PcAudioSelectionDecision(PcAudioSelectionKind.Default, defaultRender.Id, defaultRender.FriendlyName);
    }
}
