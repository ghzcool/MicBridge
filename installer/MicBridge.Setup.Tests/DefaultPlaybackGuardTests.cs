using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class DefaultPlaybackGuardTests
{
    private static AudioDeviceInfo Device(string id, string name) => new(id, name);

    private static readonly AudioDeviceInfo UnitraRender = Device("unitra-id", "Speakers (Unitra Virtual Audio Cable)");
    private static readonly AudioDeviceInfo MiTv = Device("mitv-id", "Mi TV (NVIDIA High Definition Audio)");
    private static readonly AudioDeviceInfo Realtek = Device("realtek-id", "Speakers (Realtek(R) Audio)");
    private static readonly AudioDeviceInfo Wh510 = Device("wh510-id", "WH-510");
    private static readonly AudioDeviceInfo Spdif = Device("spdif-id", "Digital Audio (S/PDIF)");
    private static readonly AudioDeviceInfo SteamSpeakers = Device("steam-spk-id", "Steam Streaming Speakers");
    private static readonly AudioDeviceInfo SteamMicRender = Device("steam-mic-id", "Speakers (Steam Streaming Microphone)");
    private static readonly AudioDeviceInfo CableInput = Device("cable-id", "CABLE Input (VB-Audio Virtual Cable)");

    [Theory]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", true)]
    [InlineData("Unitra Virtual Audio Cable", true)]
    [InlineData("Unitra Speaker", true)]
    [InlineData("Speakers (Unitra Speaker)", true)]
    [InlineData("MicBridge Virtual Speaker", true)]
    [InlineData("Speakers (Steam Streaming Microphone)", true)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", true)]
    [InlineData("Mi TV (NVIDIA High Definition Audio)", false)]
    [InlineData("Speakers (Realtek(R) Audio)", false)]
    [InlineData("WH-510", false)]
    [InlineData("Digital Audio (S/PDIF)", false)]
    [InlineData("Steam Streaming Speakers", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsVirtualMicRender_MatchesVirtualMicrophoneRenders(string? name, bool expected)
    {
        Assert.Equal(expected, DefaultPlaybackGuard.IsVirtualMicRender(name));
    }

    [Theory]
    [InlineData("Mi TV (NVIDIA High Definition Audio)", true)]
    [InlineData("Speakers (Realtek(R) Audio)", true)]
    [InlineData("WH-510", true)]
    [InlineData("Digital Audio (S/PDIF)", true)]
    [InlineData("Headphones (2- USB Audio Device)", true)]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", false)]
    [InlineData("Unitra Speaker", false)]
    [InlineData("MicBridge Virtual Speaker", false)]
    [InlineData("Speakers (Steam Streaming Microphone)", false)]
    [InlineData("Steam Streaming Speakers", false)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", false)]
    [InlineData("VB-Audio Virtual Cable", false)]
    [InlineData("VoiceMeeter Input (VB-Audio VoiceMeeter VAIO)", false)]
    [InlineData("Virtual Audio Cable", false)]
    [InlineData("Oculus Virtual Audio Device", false)]
    [InlineData("NVIDIA Virtual Audio Device (Wave Extensible) (WDM)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPhysicalCandidate_AcceptsOnlyPhysicalPlayback(string? name, bool expected)
    {
        Assert.Equal(expected, DefaultPlaybackGuard.IsPhysicalCandidate(name));
        Assert.Equal(!expected, DefaultPlaybackGuard.IsExcludedFromDefaultCandidate(name) || string.IsNullOrWhiteSpace(name));
    }

    [Fact]
    public void Plan_VirtualDefault_RestoresPreviousDefaultWhenStillActive()
    {
        var active = new[] { UnitraRender, MiTv, Realtek };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, MiTv);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPrevious, plan.Decision);
        Assert.NotNull(plan.Target);
        Assert.Equal("mitv-id", plan.Target!.Id);
        Assert.Equal("Mi TV (NVIDIA High Definition Audio)", plan.Target.FriendlyName);
    }

    [Fact]
    public void Plan_VirtualDefault_PreviousDefaultMatchedByNameWhenIdDiffers()
    {
        var active = new[] { UnitraRender, MiTv };
        var previous = Device("old-id", "Mi TV (NVIDIA High Definition Audio)");

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, previous);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPrevious, plan.Decision);
        Assert.Equal("mitv-id", plan.Target!.Id);
    }

    [Fact]
    public void Plan_VirtualDefault_WithoutPrevious_SelectsPhysicalCandidate()
    {
        var active = new[] { UnitraRender, Realtek, MiTv, SteamSpeakers };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, previousDefault: null);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPhysical, plan.Decision);
        Assert.Equal("mitv-id", plan.Target!.Id);
    }

    [Fact]
    public void Plan_VirtualDefault_PreviousMissing_FallsBackToPhysicalCandidate()
    {
        var active = new[] { UnitraRender, Realtek };
        var previous = Device("gone-id", "Mi TV (NVIDIA High Definition Audio)");

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, previous);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPhysical, plan.Decision);
        Assert.Equal("realtek-id", plan.Target!.Id);
    }

    [Fact]
    public void Plan_VirtualDefault_PreviousIsVirtual_FallsBackToPhysicalCandidate()
    {
        var active = new[] { UnitraRender, SteamSpeakers, Realtek };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, SteamSpeakers);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPhysical, plan.Decision);
        Assert.Equal("realtek-id", plan.Target!.Id);
    }

    [Fact]
    public void Plan_DefaultAlreadyPhysical_DoesNothing()
    {
        var active = new[] { UnitraRender, MiTv, Realtek };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(MiTv, active, previousDefault: null);

        Assert.Equal(DefaultPlaybackDecision.KeepCurrent, plan.Decision);
        Assert.Null(plan.Target);
    }

    [Fact]
    public void Plan_DefaultPhysical_WithPreviousDefault_DoesNothing()
    {
        var active = new[] { UnitraRender, MiTv, Realtek };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(Realtek, active, MiTv);

        Assert.Equal(DefaultPlaybackDecision.KeepCurrent, plan.Decision);
        Assert.Null(plan.Target);
    }

    [Theory]
    [InlineData("SteamMicRender")]
    [InlineData("CableInput")]
    [InlineData("LegacyUnitraSpeaker")]
    [InlineData("MicBridgeVirtualSpeaker")]
    public void Plan_AnyVirtualMicRenderDefault_TriggersSwitch(string currentKind)
    {
        AudioDeviceInfo current = currentKind switch
        {
            "SteamMicRender" => SteamMicRender,
            "CableInput" => CableInput,
            "LegacyUnitraSpeaker" => Device("legacy-id", "Speakers (Unitra Speaker)"),
            "MicBridgeVirtualSpeaker" => Device("mb-id", "MicBridge Virtual Speaker"),
            _ => throw new InvalidOperationException()
        };
        var active = new[] { current, MiTv, Realtek };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(current, active, previousDefault: null);

        Assert.Equal(DefaultPlaybackDecision.SwitchToPhysical, plan.Decision);
        Assert.Equal("mitv-id", plan.Target!.Id);
    }

    [Fact]
    public void Plan_NoPhysicalCandidates_DoesNotFail()
    {
        var active = new[] { UnitraRender, SteamSpeakers, CableInput, SteamMicRender };

        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(UnitraRender, active, previousDefault: null);

        Assert.Equal(DefaultPlaybackDecision.NoPhysicalCandidate, plan.Decision);
        Assert.Null(plan.Target);
    }

    [Fact]
    public void Plan_NullOrEmptyActiveRenders_DoesNotFail()
    {
        Assert.Equal(DefaultPlaybackDecision.NoPhysicalCandidate,
            DefaultPlaybackGuard.Plan(UnitraRender, null, null).Decision);
        Assert.Equal(DefaultPlaybackDecision.NoPhysicalCandidate,
            DefaultPlaybackGuard.Plan(UnitraRender, Array.Empty<AudioDeviceInfo>(), null).Decision);
    }

    [Fact]
    public void Plan_NoCurrentDefault_ReturnsNoCurrentDevice()
    {
        DefaultPlaybackPlan plan = DefaultPlaybackGuard.Plan(null, new[] { MiTv }, MiTv);

        Assert.Equal(DefaultPlaybackDecision.NoCurrentDevice, plan.Decision);
        Assert.Null(plan.Target);
    }

    [Fact]
    public void SelectPhysicalCandidate_PrefersWh510OverSpdifOverGeneric()
    {
        var active = new[] { Device("generic", "USB Audio Device"), Spdif, Wh510, Realtek };

        AudioDeviceInfo? candidate = DefaultPlaybackGuard.SelectPhysicalCandidate(active);

        Assert.NotNull(candidate);
        Assert.Equal("realtek-id", candidate!.Id);

        candidate = DefaultPlaybackGuard.SelectPhysicalCandidate(new[] { Device("generic", "USB Audio Device"), Spdif, Wh510 });
        Assert.Equal("wh510-id", candidate!.Id);

        candidate = DefaultPlaybackGuard.SelectPhysicalCandidate(new[] { Device("generic", "USB Audio Device"), Spdif });
        Assert.Equal("spdif-id", candidate!.Id);

        candidate = DefaultPlaybackGuard.SelectPhysicalCandidate(new[] { Device("generic", "USB Audio Device") });
        Assert.Equal("generic", candidate!.Id);
    }

    [Fact]
    public void SelectPhysicalCandidate_IgnoresAllVirtualDevices()
    {
        var active = new[] { UnitraRender, SteamMicRender, SteamSpeakers, CableInput, Device("vm", "VoiceMeeter Input") };

        Assert.Null(DefaultPlaybackGuard.SelectPhysicalCandidate(active));
    }

    [Fact]
    public void Version_Is200_AndDriverPackageStays010()
    {
        Assert.Equal("2.0.0", SetupConstants.Version);
        Assert.Equal("Unitra.Mic.Driver", SetupConstants.PackageName);
        Assert.Equal("0.1.0", SetupConstants.PackageVersion);
        Assert.Equal(SetupConstants.SysSha256, ResourceCatalog.Sys.ExpectedSha256);
        Assert.Equal(SetupConstants.InfSha256, ResourceCatalog.Inf.ExpectedSha256);
        Assert.Equal(SetupConstants.CatSha256, ResourceCatalog.Cat.ExpectedSha256);
    }

    [Fact]
    public void DefaultGuardMessages_AreLocalized()
    {
        TestPaths.WithLanguage("en", () =>
        {
            Assert.Contains("Checking default playback", Loc.T("step.defaultGuard"));
            Assert.Contains("switched", Loc.Format("step.defaultSwitched", "A", "B"));
            Assert.Contains("A", Loc.Format("step.defaultNoCandidate", "A"));
        });
        TestPaths.WithLanguage("ru", () =>
        {
            Assert.Contains("Проверка устройства воспроизведения", Loc.T("step.defaultGuard"));
            Assert.Contains("переключено", Loc.Format("step.defaultSwitched", "A", "B"));
            Assert.Contains("A", Loc.Format("step.defaultNoCandidate", "A"));
        });
    }
}
