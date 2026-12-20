namespace MicBridge.Setup.Core;

public sealed record AudioDeviceInfo(string Id, string FriendlyName);

public enum DefaultPlaybackDecision
{
    NoCurrentDevice,
    KeepCurrent,
    SwitchToPrevious,
    SwitchToPhysical,
    NoPhysicalCandidate
}

public sealed record DefaultPlaybackPlan(DefaultPlaybackDecision Decision, AudioDeviceInfo? Target);

public static class DefaultPlaybackGuard
{
    public static readonly IReadOnlyList<string> VirtualMicRenderTokens = new[]
    {
        "Unitra Virtual Audio Cable",
        "Unitra Speaker",
        "MicBridge Virtual Speaker",
        "Steam Streaming Microphone",
        "CABLE Input"
    };

    public static readonly IReadOnlyList<string> ExcludedCandidateTokens = new[]
    {
        "Unitra",
        "MicBridge Virtual",
        "Steam Streaming",
        "CABLE",
        "VB-Audio",
        "VoiceMeeter",
        "Virtual",
        "Oculus",
        "NVIDIA Virtual Audio"
    };

    public static bool IsVirtualMicRender(string? friendlyName) =>
        ContainsAny(friendlyName, VirtualMicRenderTokens);

    public static bool IsExcludedFromDefaultCandidate(string? friendlyName) =>
        ContainsAny(friendlyName, ExcludedCandidateTokens);

    public static bool IsPhysicalCandidate(string? friendlyName) =>
        !string.IsNullOrWhiteSpace(friendlyName) && !IsExcludedFromDefaultCandidate(friendlyName);

    public static DefaultPlaybackPlan Plan(
        AudioDeviceInfo? currentDefault,
        IReadOnlyList<AudioDeviceInfo>? activeRenders,
        AudioDeviceInfo? previousDefault)
    {
        if (currentDefault is null)
            return new DefaultPlaybackPlan(DefaultPlaybackDecision.NoCurrentDevice, null);

        if (!IsVirtualMicRender(currentDefault.FriendlyName))
            return new DefaultPlaybackPlan(DefaultPlaybackDecision.KeepCurrent, null);

        IReadOnlyList<AudioDeviceInfo> active = activeRenders ?? Array.Empty<AudioDeviceInfo>();

        if (previousDefault is not null && IsPhysicalCandidate(previousDefault.FriendlyName))
        {
            AudioDeviceInfo? previousActive = null;
            if (!string.IsNullOrWhiteSpace(previousDefault.Id))
            {
                previousActive = active.FirstOrDefault(d =>
                    !string.IsNullOrWhiteSpace(d.Id) &&
                    string.Equals(d.Id, previousDefault.Id, StringComparison.OrdinalIgnoreCase));
            }
            if (previousActive is null)
            {
                previousActive = active.FirstOrDefault(d =>
                    string.Equals(d.FriendlyName, previousDefault.FriendlyName, StringComparison.OrdinalIgnoreCase));
            }

            if (previousActive is not null && IsPhysicalCandidate(previousActive.FriendlyName))
                return new DefaultPlaybackPlan(DefaultPlaybackDecision.SwitchToPrevious, previousActive);
        }

        AudioDeviceInfo? candidate = SelectPhysicalCandidate(active);
        if (candidate is null)
            return new DefaultPlaybackPlan(DefaultPlaybackDecision.NoPhysicalCandidate, null);

        return new DefaultPlaybackPlan(DefaultPlaybackDecision.SwitchToPhysical, candidate);
    }

    public static AudioDeviceInfo? SelectPhysicalCandidate(IReadOnlyList<AudioDeviceInfo>? activeRenders)
    {
        if (activeRenders is null || activeRenders.Count == 0)
            return null;

        return activeRenders
            .Where(d => IsPhysicalCandidate(d.FriendlyName))
            .OrderByDescending(CandidatePriority)
            .ThenBy(d => d.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static int CandidatePriority(AudioDeviceInfo device)
    {
        string name = device.FriendlyName;
        int score = 0;
        if (Contains(name, "Mi TV")) score += 50;
        if (Contains(name, "NVIDIA High Definition Audio")) score += 30;
        if (Contains(name, "Realtek")) score += 25;
        if (Contains(name, "WH-510")) score += 20;
        if (Contains(name, "S/PDIF")) score += 15;
        if (Contains(name, "High Definition Audio")) score += 10;
        return score;
    }

    private static bool ContainsAny(string? text, IReadOnlyList<string> tokens)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;
        foreach (string token in tokens)
        {
            if (Contains(text, token))
                return true;
        }
        return false;
    }

    private static bool Contains(string text, string token) =>
        text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
}
