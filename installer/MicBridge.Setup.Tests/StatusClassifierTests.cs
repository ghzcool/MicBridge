using System.Text.Json;
using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class StatusClassifierTests
{
    private static SystemProbe Probe(
        bool devicePresent = false,
        bool deviceIsUnitra = false,
        bool servicePresent = false,
        bool serviceIsUnitra = false,
        bool speaker = false,
        bool microphone = false,
        int oemInfCount = 0) =>
        new(
            DevicePresent: devicePresent,
            DeviceIsUnitra: deviceIsUnitra,
            DeviceInstanceId: devicePresent ? @"ROOT\VirtualAudioDriver\0000" : null,
            DeviceStarted: devicePresent && deviceIsUnitra,
            DeviceProblem: 0,
            ServicePresent: servicePresent,
            ServiceIsUnitra: serviceIsUnitra,
            ServiceImagePath: null,
            SpeakerEndpoint: speaker,
            MicrophoneEndpoint: microphone,
            UnitraOemInfs: Enumerable.Range(0, oemInfCount).Select(i => $@"C:\Windows\INF\oem{i + 10}.inf").ToArray());

    private static ResourceReport ValidResources() => EmbeddedResources.Verify();

    private static ResourceReport InvalidResources() =>
        ResourceVerifier.Verify(name => name == SetupConstants.InfResource ? null : EmbeddedResources.TryLoad(name));

    [Fact]
    public void Installed_WhenBothEndpointsActive()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(
            Probe(devicePresent: true, deviceIsUnitra: true, servicePresent: true, serviceIsUnitra: true, speaker: true, microphone: true, oemInfCount: 1),
            ValidResources());

        Assert.True(status.Installed);
        Assert.False(status.Conflict);
        Assert.False(status.RepairNeeded);
        Assert.True(status.Endpoints.Pair);
        Assert.Equal(SetupExitCode.Success, status.StatusExitCode);
        Assert.Equal(InstallDecision.AlreadyInstalled, StatusClassifier.DecideInstall(status, forceReinstall: false));
        Assert.Equal(InstallDecision.Proceed, StatusClassifier.DecideInstall(status, forceReinstall: true));
        Assert.Equal(UninstallDecision.Proceed, StatusClassifier.DecideUninstall(status));
    }

    [Fact]
    public void Conflict_WhenForeignDeviceUsesHwidWithoutUnitraEndpoints()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(
            Probe(devicePresent: true, deviceIsUnitra: false, servicePresent: true, serviceIsUnitra: false),
            ValidResources());

        Assert.False(status.Installed);
        Assert.True(status.Conflict);
        Assert.Equal(SetupExitCode.Conflict, status.StatusExitCode);
        Assert.Equal(InstallDecision.Conflict, StatusClassifier.DecideInstall(status, forceReinstall: false));
        Assert.Equal(InstallDecision.Conflict, StatusClassifier.DecideInstall(status, forceReinstall: true));
        Assert.Equal(UninstallDecision.Conflict, StatusClassifier.DecideUninstall(status));
    }

    [Fact]
    public void InstalledWins_WhenEndpointsPresentEvenIfDeviceMetadataNotUnitra()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(
            Probe(devicePresent: true, deviceIsUnitra: false, speaker: true, microphone: true),
            ValidResources());

        Assert.True(status.Installed);
        Assert.False(status.Conflict);
        Assert.Equal(SetupExitCode.Success, status.StatusExitCode);
    }

    [Fact]
    public void NotInstalled_WhenNothingPresent()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(Probe(), ValidResources());

        Assert.False(status.Installed);
        Assert.False(status.Conflict);
        Assert.False(status.UnitraPackagePresent);
        Assert.Equal(SetupExitCode.Error, status.StatusExitCode);
        Assert.Equal(InstallDecision.Proceed, StatusClassifier.DecideInstall(status, forceReinstall: false));
        Assert.Equal(UninstallDecision.NothingInstalled, StatusClassifier.DecideUninstall(status));
    }

    [Fact]
    public void RepairNeeded_WhenUnitraDeviceExistsWithoutEndpoints()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(
            Probe(devicePresent: true, deviceIsUnitra: true, servicePresent: true, serviceIsUnitra: true),
            ValidResources());

        Assert.False(status.Installed);
        Assert.False(status.Conflict);
        Assert.True(status.RepairNeeded);
        Assert.Equal(InstallDecision.Proceed, StatusClassifier.DecideInstall(status, forceReinstall: false));
        Assert.Equal(UninstallDecision.Proceed, StatusClassifier.DecideUninstall(status));
    }

    [Fact]
    public void InvalidResources_TakesPrecedenceForInstallAndStatus()
    {
        DriverStatusSnapshot status = StatusClassifier.Evaluate(
            Probe(devicePresent: true, deviceIsUnitra: false),
            InvalidResources());

        Assert.False(status.ResourcesValid);
        Assert.Equal(SetupExitCode.ResourceError, status.StatusExitCode);
        Assert.Equal(InstallDecision.ResourceError, StatusClassifier.DecideInstall(status, forceReinstall: false));
    }

    [Fact]
    public void ServiceOrOemInf_CountsAsUnitraPackage()
    {
        DriverStatusSnapshot byService = StatusClassifier.Evaluate(Probe(servicePresent: true, serviceIsUnitra: true), ValidResources());
        DriverStatusSnapshot byInf = StatusClassifier.Evaluate(Probe(oemInfCount: 1), ValidResources());

        Assert.True(byService.UnitraPackagePresent);
        Assert.Equal(UninstallDecision.Proceed, StatusClassifier.DecideUninstall(byService));
        Assert.True(byInf.UnitraPackagePresent);
        Assert.Equal(UninstallDecision.Proceed, StatusClassifier.DecideUninstall(byInf));
    }

    [Fact]
    public void UnitraInfText_MatchesOnlyUnitraPackage()
    {
        string actualInf = System.Text.Encoding.Unicode.GetString(EmbeddedResources.Load(SetupConstants.InfResource));
        Assert.True(EndpointMatcher.IsUnitraInfText(actualInf));
        Assert.True(EndpointMatcher.IsUnitraInfText("Unitra Speaker ... Unitra Microphone ... ROOT\\VirtualAudioDriver"));
        Assert.True(EndpointMatcher.IsUnitraInfText(
            "ProviderName = \"Unitra\"\n\"Unitra Virtual Audio Cable\" = ROOT\\VirtualAudioDriver"));
        Assert.True(EndpointMatcher.IsUnitraInfText(
            "\"Unitra Virtual Audio Cable\"\nROOT\\VirtualAudioDriver\n\"Unitra Speaker\" \"Unitra Microphone\""));

        const string foreign = "Provider = \"VirtualDrivers\"\n\"Virtual Audio Cable\" = ROOT\\VirtualAudioDriver\n\"Virtual Speaker\", \"Virtual Microphone\"";
        Assert.False(EndpointMatcher.IsUnitraInfText(foreign));
        Assert.False(EndpointMatcher.IsUnitraInfText(null));
        Assert.False(EndpointMatcher.IsUnitraInfText(""));
        Assert.False(EndpointMatcher.IsUnitraInfText("Unitra Speaker only"));
        Assert.False(EndpointMatcher.IsUnitraInfText("Unitra Virtual Audio Cable only"));
        Assert.False(EndpointMatcher.IsUnitraInfText("ROOT\\VirtualAudioDriver only"));
    }

    [Theory]
    [InlineData("Speakers (Unitra Virtual Audio Cable)", true)]
    [InlineData("Unitra Virtual Audio Cable", true)]
    [InlineData("Unitra Speaker", true)]
    [InlineData("Speakers (Unitra Speaker)", true)]
    [InlineData("Steam Streaming Speakers", false)]
    [InlineData("Steam Streaming Microphone", false)]
    [InlineData("Unitra Microphone", false)]
    [InlineData(null, false)]
    public void EndpointMatcher_DetectsSpeaker(string? name, bool expected)
    {
        Assert.Equal(expected, EndpointMatcher.IsUnitraSpeaker(name));
    }

    [Theory]
    [InlineData("Microphone Array (Unitra Virtual Audio Cable)", true)]
    [InlineData("Unitra Virtual Audio Cable", true)]
    [InlineData("Unitra Microphone", true)]
    [InlineData("Microphone (Unitra Microphone)", true)]
    [InlineData("Microphone (Steam Streaming Microphone)", false)]
    [InlineData("Steam Streaming Speakers", false)]
    [InlineData("Unitra Speaker", false)]
    [InlineData(null, false)]
    public void EndpointMatcher_DetectsMicrophone(string? name, bool expected)
    {
        Assert.Equal(expected, EndpointMatcher.IsUnitraMicrophone(name));
    }

    [Fact]
    public void EndpointMatcher_ActualFriendlyNames_FormPair()
    {
        Assert.Equal("Speakers (Unitra Virtual Audio Cable)", SetupConstants.SpeakerFriendlyName);
        Assert.Equal("Microphone Array (Unitra Virtual Audio Cable)", SetupConstants.MicrophoneFriendlyName);
        Assert.True(EndpointMatcher.IsUnitraSpeaker(SetupConstants.SpeakerFriendlyName));
        Assert.True(EndpointMatcher.IsUnitraMicrophone(SetupConstants.MicrophoneFriendlyName));
        Assert.Equal(SetupConstants.EndpointBrandName, SetupConstants.PackageDescription);
    }

    [Fact]
    public void Formatter_ProducesTextAndJson()
    {
        TestPaths.WithLanguage("en", () =>
        {
            DriverStatusSnapshot status = StatusClassifier.Evaluate(
                Probe(devicePresent: true, deviceIsUnitra: true, servicePresent: true, serviceIsUnitra: true, speaker: true, microphone: true, oemInfCount: 1),
                ValidResources(),
                signatureValid: true);

            string text = StatusFormatter.ToText(status);
            Assert.Contains("Installed: yes", text);
            Assert.Contains("Speakers (Unitra Virtual Audio Cable)=yes", text);
            Assert.Contains("Microphone Array (Unitra Virtual Audio Cable)=yes", text);
            Assert.Contains("Unitra.Mic.Driver", text);
            Assert.Contains("Embedded resources: valid", text);
            Assert.Contains("Signature: valid", text);
            Assert.Contains("Virtual camera: not found", text);

            string json = StatusFormatter.ToJson(status);
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            Assert.Equal("MicBridge.Setup", root.GetProperty("app").GetString());
            Assert.Equal("2.1.0", root.GetProperty("version").GetString());
            Assert.True(root.GetProperty("installed").GetBoolean());
            Assert.False(root.GetProperty("conflict").GetBoolean());
            Assert.True(root.GetProperty("resourcesValid").GetBoolean());
            Assert.True(root.GetProperty("signatureValid").GetBoolean());
            Assert.True(root.GetProperty("endpoints").GetProperty("unitraSpeaker").GetBoolean());
            Assert.True(root.GetProperty("endpoints").GetProperty("unitraMicrophone").GetBoolean());
            Assert.Equal("Unitra.Mic.Driver", root.GetProperty("package").GetProperty("name").GetString());
            Assert.Equal("0.1.0", root.GetProperty("package").GetProperty("version").GetString());
            Assert.Equal(SetupConstants.SysSha256, root.GetProperty("package").GetProperty("hashes").GetProperty("sys").GetString());
            Assert.Equal(1, root.GetProperty("unitraOemInfs").GetArrayLength());
            Assert.False(root.GetProperty("virtualCameraDllPresent").GetBoolean());
            Assert.False(root.GetProperty("virtualCameraComRegistered").GetBoolean());
            Assert.Equal(SetupConstants.VirtualCameraClsid, root.GetProperty("virtualCameraClsid").GetString());
            Assert.Equal("NotFound", root.GetProperty("virtualCameraStatus").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("virtualCameraDllPath").GetString()));
        });
    }
}
