using System.Text.Json;
using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class VirtualCameraTests
{
    private const string DllPath = @"C:\Program Files\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll";

    private static VirtualCameraProbe Probe(
        bool dllPresent = true,
        bool? hashValid = true,
        string dllPath = DllPath,
        bool keyPresent = true,
        string? serverPath = DllPath,
        string? threadingModel = "Both") =>
        new(dllPresent, hashValid, dllPath, keyPresent, serverPath, threadingModel);

    [Fact]
    public void Layout_PathsAndRegistryKeys()
    {
        Assert.Equal(
            @"C:\Program Files\MicBridge\VirtualCamera",
            VirtualCameraLayout.GetInstallDirectory(@"C:\Program Files"));
        Assert.Equal(
            @"C:\Program Files\MicBridge",
            VirtualCameraLayout.GetCompanyDirectory(@"C:\Program Files"));
        Assert.Equal(
            DllPath,
            VirtualCameraLayout.GetDllPath(@"C:\Program Files"));
        Assert.Equal(
            @"C:\Windows\System32\regsvr32.exe",
            VirtualCameraLayout.GetRegsvr32Path(@"C:\Windows\System32"));
        Assert.Equal(
            @"Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}\InProcServer32",
            VirtualCameraLayout.GetInProcServer32RegistryPath());
        Assert.Equal(
            @"Software\Classes\CLSID\{637020d5-4c0c-458f-a398-da7cfd406771}",
            VirtualCameraLayout.GetClsidRegistryPath());
        Assert.Equal("{637020d5-4c0c-458f-a398-da7cfd406771}", SetupConstants.VirtualCameraClsid);
        Assert.Equal("MicBridge Virtual Camera", SetupConstants.VirtualCameraFriendlyName);
        Assert.Equal("Both", SetupConstants.VirtualCameraThreadingModel);
    }

    [Fact]
    public void Layout_Regsvr32Arguments()
    {
        Assert.Equal(new[] { "/s", DllPath }, VirtualCameraLayout.BuildRegisterArguments(DllPath));
        Assert.Equal(new[] { "/s", "/u", DllPath }, VirtualCameraLayout.BuildUnregisterArguments(DllPath));
        Assert.Equal(
            "regsvr32.exe /s \"C:\\Program Files\\MicBridge\\VirtualCamera\\MicBridge.VCam.Source.dll\"",
            VirtualCameraLayout.FormatCommand("regsvr32.exe", VirtualCameraLayout.BuildRegisterArguments(DllPath)));
        Assert.Equal(
            "regsvr32.exe /s /u \"C:\\Program Files\\MicBridge\\VirtualCamera\\MicBridge.VCam.Source.dll\"",
            VirtualCameraLayout.FormatCommand("regsvr32.exe", VirtualCameraLayout.BuildUnregisterArguments(DllPath)));
    }

    [Theory]
    [InlineData(@"C:\Program Files\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll", true)]
    [InlineData("\"c:/program files/micbridge/virtualcamera/micbridge.vcam.source.dll\"", true)]
    [InlineData(@"C:\Program Files\MicBridge\VirtualCamera\MicBridge.VCam.Source.dll\", true)]
    [InlineData(@"C:\Other\MicBridge.VCam.Source.dll", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void Layout_PathsEqual_NormalizesQuotesSlashesCase(string? other, bool expected)
    {
        Assert.Equal(expected, VirtualCameraLayout.PathsEqual(DllPath, other));
    }

    [Fact]
    public void Classifier_Installed()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe());

        Assert.Equal(VirtualCameraState.Installed, snapshot.Status);
        Assert.True(snapshot.Installed);
        Assert.True(snapshot.DllPresent);
        Assert.True(snapshot.DllValid);
        Assert.True(snapshot.ComRegistered);
        Assert.Null(snapshot.Warning);
        Assert.Equal(SetupConstants.VirtualCameraClsid, snapshot.Clsid);
        Assert.Equal("camera.status.installed", snapshot.StatusKey);
    }

    [Fact]
    public void Classifier_DllPresentButNotRegistered()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe(keyPresent: false, serverPath: null, threadingModel: null));

        Assert.Equal(VirtualCameraState.NotRegistered, snapshot.Status);
        Assert.False(snapshot.Installed);
        Assert.True(snapshot.DllPresent);
        Assert.True(snapshot.DllValid);
        Assert.False(snapshot.ComRegistered);
        Assert.NotNull(snapshot.Warning);
        Assert.Contains("not registered", snapshot.Warning);
    }

    [Theory]
    [InlineData(@"C:\Other\MicBridge.VCam.Source.dll", "Both")]
    [InlineData(DllPath, "Apartment")]
    [InlineData(DllPath, null)]
    public void Classifier_RegisteredPathOrThreadingModelMismatch_IsNotRegistered(string? serverPath, string? threadingModel)
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe(serverPath: serverPath, threadingModel: threadingModel));

        Assert.Equal(VirtualCameraState.NotRegistered, snapshot.Status);
        Assert.False(snapshot.ComRegistered);
        Assert.NotNull(snapshot.Warning);
    }

    [Fact]
    public void Classifier_InvalidDllHash()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe(hashValid: false));

        Assert.Equal(VirtualCameraState.Invalid, snapshot.Status);
        Assert.False(snapshot.Installed);
        Assert.True(snapshot.DllPresent);
        Assert.False(snapshot.DllValid);
        Assert.True(snapshot.ComRegistered);
        Assert.NotNull(snapshot.Warning);
        Assert.Contains("SHA-256", snapshot.Warning);
    }

    [Fact]
    public void Classifier_NotFound()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe(
            dllPresent: false,
            hashValid: null,
            keyPresent: false,
            serverPath: null,
            threadingModel: null));

        Assert.Equal(VirtualCameraState.NotFound, snapshot.Status);
        Assert.False(snapshot.Installed);
        Assert.False(snapshot.DllPresent);
        Assert.False(snapshot.DllValid);
        Assert.False(snapshot.ComRegistered);
        Assert.Null(snapshot.Warning);
    }

    [Fact]
    public void Classifier_MissingDllButComKeyExists()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.Evaluate(Probe(dllPresent: false, hashValid: null, keyPresent: true));

        Assert.Equal(VirtualCameraState.NotFound, snapshot.Status);
        Assert.False(snapshot.DllPresent);
        Assert.True(snapshot.ComRegistered);
        Assert.NotNull(snapshot.Warning);
        Assert.Contains("DLL is missing", snapshot.Warning);
    }

    [Fact]
    public void Classifier_NotFoundHelper_UsesExpectedPath()
    {
        VirtualCameraSnapshot snapshot = VirtualCameraClassifier.NotFound(@"C:\Program Files");

        Assert.Equal(VirtualCameraState.NotFound, snapshot.Status);
        Assert.Equal(DllPath, snapshot.DllPath);
        Assert.Equal("camera.status.notFound", snapshot.StatusKey);
    }

    [Fact]
    public void Classifier_StatusKeysExistInBothLanguages()
    {
        foreach (VirtualCameraState state in Enum.GetValues<VirtualCameraState>())
        {
            string key = VirtualCameraClassifier.StatusKey(state);
            Assert.True(Loc.Strings("en").ContainsKey(key), "missing en key: " + key);
            Assert.True(Loc.Strings("ru").ContainsKey(key), "missing ru key: " + key);
        }
    }

    [Fact]
    public void StatusFormatter_IncludesVirtualCameraFields()
    {
        TestPaths.WithLanguage("en", () =>
        {
            VirtualCameraSnapshot camera = VirtualCameraClassifier.Evaluate(Probe());
            DriverStatusSnapshot status = StatusClassifier.Evaluate(
                new SystemProbe(false, false, null, false, 0, false, false, null, false, false, Array.Empty<string>()),
                EmbeddedResources.Verify(),
                signatureValid: true,
                signatureDetail: "ok",
                virtualCamera: camera);

            string text = StatusFormatter.ToText(status);
            Assert.Contains("Virtual camera: installed", text);
            Assert.Contains(DllPath, text);

            string json = StatusFormatter.ToJson(status);
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            Assert.True(root.GetProperty("virtualCameraDllPresent").GetBoolean());
            Assert.Equal(DllPath, root.GetProperty("virtualCameraDllPath").GetString());
            Assert.True(root.GetProperty("virtualCameraDllValid").GetBoolean());
            Assert.True(root.GetProperty("virtualCameraComRegistered").GetBoolean());
            Assert.Equal(SetupConstants.VirtualCameraClsid, root.GetProperty("virtualCameraClsid").GetString());
            Assert.Equal("Installed", root.GetProperty("virtualCameraStatus").GetString());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("virtualCameraWarning").ValueKind);
        });
    }

    [Fact]
    public void StatusFormatter_NotRegisteredWarningInJson()
    {
        TestPaths.WithLanguage("en", () =>
        {
            VirtualCameraSnapshot camera = VirtualCameraClassifier.Evaluate(Probe(keyPresent: false, serverPath: null, threadingModel: null));
            DriverStatusSnapshot status = StatusClassifier.Evaluate(
                new SystemProbe(false, false, null, false, 0, false, false, null, false, false, Array.Empty<string>()),
                EmbeddedResources.Verify(),
                signatureValid: true,
                signatureDetail: "ok",
                virtualCamera: camera);

            string text = StatusFormatter.ToText(status);
            Assert.Contains("Virtual camera: not registered", text);

            using JsonDocument document = JsonDocument.Parse(StatusFormatter.ToJson(status));
            JsonElement root = document.RootElement;
            Assert.False(root.GetProperty("virtualCameraComRegistered").GetBoolean());
            Assert.Equal("NotRegistered", root.GetProperty("virtualCameraStatus").GetString());
            Assert.NotEqual(JsonValueKind.Null, root.GetProperty("virtualCameraWarning").ValueKind);
        });
    }

    [Fact]
    public void Outcome_WarningDoesNotChangeExitCode()
    {
        SetupOutcome outcome = SetupOutcome.Create(OutcomeKind.Success) with { Warning = "Virtual camera warning: test" };

        Assert.Equal(OutcomeKind.Success, outcome.Kind);
        Assert.Equal(0, outcome.Code);
        Assert.Equal("Virtual camera warning: test", outcome.Warning);

        SetupOutcome already = SetupOutcome.Create(OutcomeKind.AlreadyInstalled) with { Warning = "warn" };
        Assert.Equal(0, already.Code);
        Assert.Equal("warn", already.Warning);
    }

    [Fact]
    public void CameraMessages_AreLocalizedEnAndRu()
    {
        TestPaths.WithLanguage("en", () =>
        {
            Assert.Contains("Virtual camera", Loc.Format("status.camera", Loc.T("camera.status.installed")));
            Assert.Contains("not registered", Loc.T("camera.status.notRegistered"));
            Assert.Contains("Virtual camera", Loc.Format("msg.camera.warning", "detail"));
            Assert.Contains("Virtual camera", Loc.Format("cli.status.camera", Loc.T("camera.status.notFound"), DllPath));
        });
        TestPaths.WithLanguage("ru", () =>
        {
            Assert.Contains("Виртуальная камера", Loc.Format("status.camera", Loc.T("camera.status.installed")));
            Assert.Contains("не зарегистрирована", Loc.T("camera.status.notRegistered"));
            Assert.Contains("виртуальной камеры", Loc.Format("msg.camera.warning", "detail"));
            Assert.Contains("Виртуальная камера", Loc.Format("cli.status.camera", Loc.T("camera.status.notFound"), DllPath));
        });
    }
}
