using MicBridge.Core.Audio;

namespace MicBridge.Tests;

public class VirtualMicPairSelectorTests
{
    private static AudioEndpointInfo Ep(string id, string name) => new(id, name);

    // Фактические FriendlyName драйвера UnitraMic в MMDevice.
    private static readonly AudioEndpointInfo[] UnitraRenders =
    {
        Ep("unitra-render-id", "Speakers (Unitra Virtual Audio Cable)"),
    };

    private static readonly AudioEndpointInfo[] UnitraCaptures =
    {
        Ep("unitra-capture-id", "Microphone Array (Unitra Virtual Audio Cable)"),
    };

    private static readonly AudioEndpointInfo[] LegacyUnitraRenders =
    {
        Ep("legacy-unitra-render-id", "Speakers (Unitra Speaker)"),
    };

    private static readonly AudioEndpointInfo[] LegacyUnitraCaptures =
    {
        Ep("legacy-unitra-capture-id", "Microphone (Unitra Microphone)"),
    };

    private static readonly AudioEndpointInfo[] SteamRenders =
    {
        Ep("steam-spk-id", "Speakers (Steam Streaming Speakers)"),
        Ep("steam-mic-render-id", "Speakers (Steam Streaming Microphone)"),
    };

    private static readonly AudioEndpointInfo[] SteamCaptures =
    {
        Ep("steam-mic-capture-id", "Microphone (Steam Streaming Microphone)"),
    };

    private static readonly AudioEndpointInfo[] VbRenders =
    {
        Ep("vb-in-id", "CABLE Input (VB-Audio Virtual Cable)"),
    };

    private static readonly AudioEndpointInfo[] VbCaptures =
    {
        Ep("vb-out-id", "CABLE Output (VB-Audio Virtual Cable)"),
    };

    [Fact]
    public void Select_UnitraCablePair_ReturnsBuiltInMicBridgeVirtualMicrophone()
    {
        var pair = VirtualMicPairSelector.Select(UnitraRenders, UnitraCaptures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.True(pair.IsBuiltIn);
        Assert.False(pair.IsSteam);
        Assert.False(pair.IsVbCable);
        Assert.Equal("MicBridge Virtual Microphone", pair.DisplayName);
        Assert.Equal("Speakers (Unitra Virtual Audio Cable)", pair.RenderDeviceName);
        Assert.Equal("unitra-render-id", pair.RenderDeviceId);
        Assert.Equal("Microphone Array (Unitra Virtual Audio Cable)", pair.CaptureDeviceName);
        Assert.Equal("unitra-capture-id", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_PrefersUnitraCablePair_OverSteamAndVbCable()
    {
        var renders = VbRenders.Concat(SteamRenders).Concat(UnitraRenders).Reverse().ToArray();
        var captures = VbCaptures.Concat(SteamCaptures).Concat(UnitraCaptures).Reverse().ToArray();

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.Equal("MicBridge Virtual Microphone", pair.DisplayName);
        Assert.Equal("Speakers (Unitra Virtual Audio Cable)", pair.RenderDeviceName);
        Assert.Equal("unitra-render-id", pair.RenderDeviceId);
        Assert.Equal("Microphone Array (Unitra Virtual Audio Cable)", pair.CaptureDeviceName);
        Assert.Equal("unitra-capture-id", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_WithoutUnitra_FallsBackToSteamStreamingMicrophone()
    {
        var renders = VbRenders.Concat(SteamRenders).ToArray();
        var captures = VbCaptures.Concat(SteamCaptures).ToArray();

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.SteamStreamingMicrophone, pair!.Kind);
        Assert.True(pair.IsSteam);
        Assert.False(pair.IsBuiltIn);
        Assert.Equal("Steam Streaming Microphone", pair.DisplayName);
        // Предпочтение префиксу «Speakers (» / «Microphone (» при наличии нескольких точек.
        Assert.Equal("Speakers (Steam Streaming Microphone)", pair.RenderDeviceName);
        Assert.Equal("steam-mic-render-id", pair.RenderDeviceId);
        Assert.Equal("Microphone (Steam Streaming Microphone)", pair.CaptureDeviceName);
        Assert.Equal("steam-mic-capture-id", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_WithoutUnitraAndSteam_FallsBackToVbAudioVirtualCable()
    {
        var pair = VirtualMicPairSelector.Select(VbRenders, VbCaptures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.VbAudioVirtualCable, pair!.Kind);
        Assert.True(pair.IsVbCable);
        Assert.False(pair.IsBuiltIn);
        Assert.Equal("VB-Audio Virtual Cable", pair.DisplayName);
        Assert.Equal("CABLE Input (VB-Audio Virtual Cable)", pair.RenderDeviceName);
        Assert.Equal("vb-in-id", pair.RenderDeviceId);
        Assert.Equal("CABLE Output (VB-Audio Virtual Cable)", pair.CaptureDeviceName);
        Assert.Equal("vb-out-id", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_UnitraAliases_AreRecognizedAsBuiltIn()
    {
        var renders = new[] { Ep("alias-render", "Speakers (MicBridge Virtual Speaker)") };
        var captures = new[] { Ep("alias-capture", "Microphone (MicBridge Virtual Microphone)") };

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.Equal("MicBridge Virtual Microphone", pair.DisplayName);
        Assert.Equal("Speakers (MicBridge Virtual Speaker)", pair.RenderDeviceName);
        Assert.Equal("Microphone (MicBridge Virtual Microphone)", pair.CaptureDeviceName);
    }

    [Fact]
    public void Select_LegacyUnitraSpeakerMicrophone_AreRecognizedAsBuiltInAlias()
    {
        var pair = VirtualMicPairSelector.Select(LegacyUnitraRenders, LegacyUnitraCaptures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.Equal("MicBridge Virtual Microphone", pair.DisplayName);
        Assert.Equal("Speakers (Unitra Speaker)", pair.RenderDeviceName);
        Assert.Equal("legacy-unitra-render-id", pair.RenderDeviceId);
        Assert.Equal("Microphone (Unitra Microphone)", pair.CaptureDeviceName);
        Assert.Equal("legacy-unitra-capture-id", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_UnitraCablePreferredOverLegacyAndAliases_WhenAllPresent()
    {
        var renders = new[]
        {
            Ep("alias-render", "Speakers (MicBridge Virtual Speaker)"),
            Ep("legacy-unitra-render-id", "Speakers (Unitra Speaker)"),
            Ep("unitra-render-id", "Speakers (Unitra Virtual Audio Cable)"),
        };
        var captures = new[]
        {
            Ep("alias-capture", "Microphone (MicBridge Virtual Microphone)"),
            Ep("legacy-unitra-capture-id", "Microphone (Unitra Microphone)"),
            Ep("unitra-capture-id", "Microphone Array (Unitra Virtual Audio Cable)"),
        };

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.Equal("unitra-render-id", pair.RenderDeviceId);
        Assert.Equal("unitra-capture-id", pair.CaptureDeviceId);
        Assert.Equal("Speakers (Unitra Virtual Audio Cable)", pair.RenderDeviceName);
        Assert.Equal("Microphone Array (Unitra Virtual Audio Cable)", pair.CaptureDeviceName);
    }

    [Fact]
    public void Select_PartialUnitraPair_FallsBackToCompleteSteamPair()
    {
        var namesOnlyRender = VirtualMicPairSelector.Select(UnitraRenders, Array.Empty<AudioEndpointInfo>());
        Assert.Null(namesOnlyRender);

        var renders = UnitraRenders.Concat(SteamRenders).ToArray();
        var pair = VirtualMicPairSelector.Select(renders, SteamCaptures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.SteamStreamingMicrophone, pair!.Kind);
        Assert.Equal("Steam Streaming Microphone", pair.DisplayName);
        Assert.Equal("Microphone (Steam Streaming Microphone)", pair.CaptureDeviceName);
    }

    [Fact]
    public void Select_MixedUnitraSchemePoints_DoNotFormPair()
    {
        // Фактический render «Unitra Virtual Audio Cable» + capture со старым именем не должны склеиваться в одну пару.
        Assert.Null(VirtualMicPairSelector.Select(UnitraRenders, LegacyUnitraCaptures));
        Assert.Null(VirtualMicPairSelector.Select(LegacyUnitraRenders, UnitraCaptures));
    }

    [Fact]
    public void Select_NoFalsePositives_ForSimilarNamesAndIncompletePairs()
    {
        var fakeRenders = new[]
        {
            Ep("x1", "Speakers (Unitra Speakerphone)"),
            Ep("x2", "Speakers (NotUnitra Speaker)"),
            Ep("x3", "Speakers (Unitra Speakers)"),
            Ep("x4", "Speakers (Steam Streaming Microphone)"),
            Ep("x5", "Speakers (Unitra Virtual Audio Cables)"),
            Ep("x6", "Speakers (NotUnitra Virtual Audio Cable)"),
        };
        var fakeCaptures = new[]
        {
            Ep("y1", "Microphone (Unitra Microphones)"),
            Ep("y2", "Microphone (Steam Streaming Microphone)"),
            Ep("y3", "Microphone Array (Unitra Virtual Audio Cables)"),
        };

        // Ложные имена Unitra не мешают резервной паре Steam.
        var pair = VirtualMicPairSelector.Select(fakeRenders, fakeCaptures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.SteamStreamingMicrophone, pair!.Kind);
        Assert.Equal("x4", pair.RenderDeviceId);
        Assert.Equal("y2", pair.CaptureDeviceId);
    }

    [Fact]
    public void Select_NoFalsePositive_WhenOnlyLookalikeUnitraDevicesPresent()
    {
        var fakeRenders = new[]
        {
            Ep("x1", "Speakers (Unitra Speakerphone)"),
            Ep("x2", "Speakers (NotUnitra Speaker)"),
            Ep("x3", "Speakers (Unitra Virtual Audio Cables)"),
            Ep("x4", "Speakers (NotUnitra Virtual Audio Cable)"),
        };
        var fakeCaptures = new[]
        {
            Ep("y1", "Microphone (Unitra Microphones)"),
            Ep("y2", "Microphone (Unitra Microphones Extra)"),
            Ep("y3", "Microphone Array (Unitra Virtual Audio Cables)"),
            Ep("y4", "Microphone Array (NotUnitra Virtual Audio Cable)"),
        };

        Assert.Null(VirtualMicPairSelector.Select(fakeRenders, fakeCaptures));
    }

    [Fact]
    public void Select_IsCaseInsensitive()
    {
        var renders = new[] { Ep("r", "SPEAKERS (UNITRA VIRTUAL AUDIO CABLE)") };
        var captures = new[] { Ep("c", "microphone array (unitra virtual audio cable)") };

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.MicBridgeVirtualMicrophone, pair!.Kind);
        Assert.Equal("MicBridge Virtual Microphone", pair.DisplayName);
        Assert.Equal("microphone array (unitra virtual audio cable)", pair.CaptureDeviceName);
    }

    [Fact]
    public void Select_NullEmptyAndIncompleteInputs_ReturnNull()
    {
        Assert.Null(VirtualMicPairSelector.Select(null, null));
        Assert.Null(VirtualMicPairSelector.Select(Array.Empty<AudioEndpointInfo>(), Array.Empty<AudioEndpointInfo>()));
        Assert.Null(VirtualMicPairSelector.Select(SteamRenders, Array.Empty<AudioEndpointInfo>()));
        Assert.Null(VirtualMicPairSelector.Select(Array.Empty<AudioEndpointInfo>(), SteamCaptures));
        Assert.Null(VirtualMicPairSelector.Select(VbRenders, SteamCaptures));
    }

    [Fact]
    public void Select_EmptyFriendlyNames_AreIgnored()
    {
        var renders = new[] { Ep("empty-r", ""), Ep("steam-r", "Speakers (Steam Streaming Microphone)") };
        var captures = new[] { Ep("empty-c", ""), Ep("steam-c", "Microphone (Steam Streaming Microphone)") };

        var pair = VirtualMicPairSelector.Select(renders, captures);

        Assert.NotNull(pair);
        Assert.Equal(VirtualMicKind.SteamStreamingMicrophone, pair!.Kind);
        Assert.Equal("steam-r", pair.RenderDeviceId);
        Assert.Equal("steam-c", pair.CaptureDeviceId);
    }

    [Theory]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", "Unitra Virtual Audio Cable", true)]
    [InlineData("Microphone Array (Unitra Virtual Audio Cable)", "Unitra Virtual Audio Cable", true)]
    [InlineData("SPEAKERS (UNITRA VIRTUAL AUDIO CABLE)", "Unitra Virtual Audio Cable", true)]
    [InlineData("Speakers (Unitra Virtual Audio Cables)", "Unitra Virtual Audio Cable", false)]
    [InlineData("Speakers (NotUnitra Virtual Audio Cable)", "Unitra Virtual Audio Cable", false)]
    [InlineData("Speakers (Unitra Speaker)", "Unitra Speaker", true)]
    [InlineData("SPEAKERS (UNITRA SPEAKER)", "Unitra Speaker", true)]
    [InlineData("Unitra Speaker", "Unitra Speaker", true)]
    [InlineData("Speakers (Unitra Speakerphone)", "Unitra Speaker", false)]
    [InlineData("Speakers (NotUnitra Speaker)", "Unitra Speaker", false)]
    [InlineData("Speakers (Unitra Speakers)", "Unitra Speaker", false)]
    [InlineData("Microphone (Unitra Microphone)", "Unitra Microphone", true)]
    [InlineData("Microphone (Unitra Microphones)", "Unitra Microphone", false)]
    [InlineData("", "Unitra Speaker", false)]
    [InlineData("Speakers (Unitra Speaker)", "", false)]
    public void ContainsDeviceToken_MatchesWholeWordsOnly(string name, string token, bool expected)
    {
        Assert.Equal(expected, VirtualMicPairSelector.ContainsDeviceToken(name, token));
    }
}
