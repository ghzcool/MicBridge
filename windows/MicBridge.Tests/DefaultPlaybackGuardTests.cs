using MicBridge.Core.Audio;

namespace MicBridge.Tests;

public class DefaultPlaybackGuardTests
{
    private static AudioEndpointInfo Ep(string id, string name) => new(id, name);

    private static readonly AudioEndpointInfo[] MixedRenders =
    {
        Ep("unitra-capture", "Microphone Array (Unitra Virtual Audio Cable)"),
        Ep("steam-spk", "Speakers (Steam Streaming Speakers)"),
        Ep("spdif", "Digital Audio (S/PDIF) (2- High Definition Audio Device)"),
        Ep("unitra-render", "Speakers (Unitra Virtual Audio Cable)"),
        Ep("mi-tv", "Mi TV (NVIDIA High Definition Audio)"),
        Ep("steam-mic", "Speakers (Steam Streaming Microphone)"),
        Ep("oculus", "Headphones (Oculus Virtual Audio Device)"),
        Ep("vb-in", "CABLE Input (VB-Audio Virtual Cable)"),
    };

    [Theory]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", true)]
    [InlineData("Speakers (Unitra Speaker)", true)]
    [InlineData("Speakers (MicBridge Virtual Speaker)", true)]
    [InlineData("Speakers (Steam Streaming Microphone)", true)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", true)]
    [InlineData("Speakers (Steam Streaming Speakers)", false)]
    [InlineData("Mi TV (NVIDIA High Definition Audio)", false)]
    [InlineData("Speakers (Realtek(R) Audio)", false)]
    [InlineData("Headset (WH-CH510)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsVirtualMicRender_ClassifiesOnlyMicrophoneRenderEndpoints(string? name, bool expected)
    {
        Assert.Equal(expected, DefaultPlaybackClassifier.IsVirtualMicRender(name));
    }

    [Theory]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", false)]
    [InlineData("Speakers (Steam Streaming Speakers)", false)]
    [InlineData("Speakers (Steam Streaming Microphone)", false)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", false)]
    [InlineData("Headphones (Oculus Virtual Audio Device)", false)]
    [InlineData("Speakers (VoiceMeeter Input)", false)]
    [InlineData("Speakers (NVIDIA Virtual Audio Device)", false)]
    [InlineData("Speakers (Virtual Desktop Audio)", false)]
    [InlineData("Mi TV (NVIDIA High Definition Audio)", true)]
    [InlineData("Digital Audio (S/PDIF) (2- High Definition Audio Device)", true)]
    [InlineData("Speakers (Realtek(R) Audio)", true)]
    [InlineData("Headset (WH-CH510)", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPhysicalRenderCandidate_ExcludesVirtualRenders(string? name, bool expected)
    {
        Assert.Equal(expected, DefaultPlaybackClassifier.IsPhysicalRenderCandidate(name));
    }

    [Fact]
    public void PickBestPhysicalCandidate_PrefersMainHdmiOutput_OverSpdifAndSkipsVirtualDevices()
    {
        var best = DefaultPlaybackClassifier.PickBestPhysicalCandidate(MixedRenders);

        Assert.NotNull(best);
        Assert.Equal("Mi TV (NVIDIA High Definition Audio)", best!.FriendlyName);
        Assert.Equal("mi-tv", best.Id);
        Assert.True(DefaultPlaybackClassifier.ScorePhysicalCandidate("Mi TV (NVIDIA High Definition Audio)") >
                    DefaultPlaybackClassifier.ScorePhysicalCandidate("Digital Audio (S/PDIF) (2- High Definition Audio Device)"));
        Assert.Equal(int.MinValue, DefaultPlaybackClassifier.ScorePhysicalCandidate("Speakers (Unitra Virtual Audio Cable)"));
    }

    [Fact]
    public void PickBestPhysicalCandidate_ReturnsNull_WhenOnlyVirtualRendersExist()
    {
        var virtualOnly = new[]
        {
            Ep("unitra", "Speakers (Unitra Virtual Audio Cable)"),
            Ep("steam", "Speakers (Steam Streaming Microphone)"),
            Ep("steam-spk", "Speakers (Steam Streaming Speakers)"),
            Ep("vb", "CABLE Input (VB-Audio Virtual Cable)"),
            Ep("oculus", "Headphones (Oculus Virtual Audio Device)"),
        };

        Assert.Null(DefaultPlaybackClassifier.PickBestPhysicalCandidate(virtualOnly));
        Assert.Null(DefaultPlaybackClassifier.PickBestPhysicalCandidate(null));
    }

    [Fact]
    public void Decide_RedirectsVirtualMicrophoneDefault_ToPhysicalCandidate()
    {
        var unitra = DefaultPlaybackClassifier.Decide("Speakers (Unitra Virtual Audio Cable)", MixedRenders);
        Assert.Equal(DefaultPlaybackAction.Redirect, unitra.Action);
        Assert.Equal("Mi TV (NVIDIA High Definition Audio)", unitra.Target!.FriendlyName);
        Assert.Equal("Speakers (Unitra Virtual Audio Cable)", unitra.DefaultDeviceName);

        var steam = DefaultPlaybackClassifier.Decide("Speakers (Steam Streaming Microphone)", MixedRenders);
        Assert.Equal(DefaultPlaybackAction.Redirect, steam.Action);
        Assert.Equal("mi-tv", steam.Target!.Id);

        var vb = DefaultPlaybackClassifier.Decide("CABLE Input (VB-Audio Virtual Cable)", MixedRenders);
        Assert.Equal(DefaultPlaybackAction.Redirect, vb.Action);
        Assert.Equal("mi-tv", vb.Target!.Id);
    }

    [Fact]
    public void Decide_NoChange_ForPhysicalDefault_AndAllowedSteamStreamingSpeakers()
    {
        var physical = DefaultPlaybackClassifier.Decide("Mi TV (NVIDIA High Definition Audio)", MixedRenders);
        Assert.Equal(DefaultPlaybackAction.NoChange, physical.Action);
        Assert.Null(physical.Target);

        var steamSpeakers = DefaultPlaybackClassifier.Decide("Speakers (Steam Streaming Speakers)", MixedRenders);
        Assert.Equal(DefaultPlaybackAction.NoChange, steamSpeakers.Action);
        Assert.Null(steamSpeakers.Target);
    }

    [Fact]
    public void Decide_NoCandidate_WhenDefaultIsVirtualMicrophone_AndNoPhysicalDeviceExists()
    {
        var virtualOnly = new[]
        {
            Ep("unitra", "Speakers (Unitra Virtual Audio Cable)"),
            Ep("steam-spk", "Speakers (Steam Streaming Speakers)"),
        };

        var decision = DefaultPlaybackClassifier.Decide("Speakers (Unitra Virtual Audio Cable)", virtualOnly);
        Assert.Equal(DefaultPlaybackAction.NoCandidate, decision.Action);
        Assert.Null(decision.Target);
    }

    [Fact]
    public void PcAudioSelector_WithoutEnv_UsesPhysicalDefaultDirectly()
    {
        var decision = PcAudioDeviceSelector.Select(
            null,
            Ep("mi-tv", "Mi TV (NVIDIA High Definition Audio)"),
            MixedRenders);

        Assert.Equal(PcAudioSelectionKind.Default, decision.Kind);
        Assert.Equal("mi-tv", decision.DeviceId);
        Assert.Equal("Mi TV (NVIDIA High Definition Audio)", decision.DeviceName);
    }

    [Fact]
    public void PcAudioSelector_DefaultSteamStreamingSpeakers_IsAllowedAsLoopbackSource()
    {
        var decision = PcAudioDeviceSelector.Select(
            null,
            Ep("steam-spk", "Speakers (Steam Streaming Speakers)"),
            MixedRenders);

        Assert.Equal(PcAudioSelectionKind.Default, decision.Kind);
        Assert.Equal("steam-spk", decision.DeviceId);
    }

    [Fact]
    public void PcAudioSelector_DefaultVirtualMicrophone_RedirectsToPhysicalCandidate()
    {
        var unitra = PcAudioDeviceSelector.Select(
            null,
            Ep("unitra-render", "Speakers (Unitra Virtual Audio Cable)"),
            MixedRenders);
        Assert.Equal(PcAudioSelectionKind.Candidate, unitra.Kind);
        Assert.Equal("mi-tv", unitra.DeviceId);
        Assert.Equal("Mi TV (NVIDIA High Definition Audio)", unitra.DeviceName);

        var steam = PcAudioDeviceSelector.Select(
            null,
            Ep("steam-mic", "Speakers (Steam Streaming Microphone)"),
            MixedRenders);
        Assert.Equal(PcAudioSelectionKind.Candidate, steam.Kind);
        Assert.Equal("mi-tv", steam.DeviceId);

        var vb = PcAudioDeviceSelector.Select(
            null,
            Ep("vb-in", "CABLE Input (VB-Audio Virtual Cable)"),
            MixedRenders);
        Assert.Equal(PcAudioSelectionKind.Candidate, vb.Kind);
        Assert.Equal("mi-tv", vb.DeviceId);
    }

    [Fact]
    public void PcAudioSelector_EnvOverride_KeepsLegacySubstringBehaviorIncludingVirtualDevices()
    {
        var decision = PcAudioDeviceSelector.Select(
            "steam streaming microphone",
            Ep("mi-tv", "Mi TV (NVIDIA High Definition Audio)"),
            MixedRenders);

        Assert.Equal(PcAudioSelectionKind.Candidate, decision.Kind);
        Assert.Equal("steam-mic", decision.DeviceId);
        Assert.Equal("Speakers (Steam Streaming Microphone)", decision.DeviceName);

        var missing = PcAudioDeviceSelector.Select(
            "__nonexistent__",
            Ep("mi-tv", "Mi TV (NVIDIA High Definition Audio)"),
            MixedRenders);
        Assert.Equal(PcAudioSelectionKind.EnvNotFound, missing.Kind);
    }

    [Fact]
    public void PcAudioSelector_VirtualDefaultWithoutPhysicalCandidate_ReturnsNoPhysicalCandidate()
    {
        var virtualOnly = new[]
        {
            Ep("unitra", "Speakers (Unitra Virtual Audio Cable)"),
            Ep("steam", "Speakers (Steam Streaming Microphone)"),
            Ep("steam-spk", "Speakers (Steam Streaming Speakers)"),
            Ep("vb", "CABLE Input (VB-Audio Virtual Cable)"),
        };

        var decision = PcAudioDeviceSelector.Select(
            null,
            Ep("unitra", "Speakers (Unitra Virtual Audio Cable)"),
            virtualOnly);

        Assert.Equal(PcAudioSelectionKind.NoPhysicalCandidate, decision.Kind);
        Assert.Null(decision.DeviceId);
    }

    [Fact]
    public void PcAudioSelector_NullDefault_ReturnsDefaultUnavailable()
    {
        var decision = PcAudioDeviceSelector.Select(null, null, MixedRenders);
        Assert.Equal(PcAudioSelectionKind.DefaultUnavailable, decision.Kind);
    }
}
