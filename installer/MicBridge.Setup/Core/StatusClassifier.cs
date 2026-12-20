namespace MicBridge.Setup.Core;

public enum InstallDecision
{
    Proceed,
    AlreadyInstalled,
    Conflict,
    ResourceError
}

public enum UninstallDecision
{
    Proceed,
    NothingInstalled,
    Conflict
}

public static class EndpointMatcher
{
    public static bool IsUnitraSpeaker(string? friendlyName) =>
        friendlyName is not null &&
        (friendlyName.Contains(SetupConstants.EndpointBrandName, StringComparison.OrdinalIgnoreCase) ||
         friendlyName.Contains(SetupConstants.SpeakerEndpointName, StringComparison.OrdinalIgnoreCase));

    public static bool IsUnitraMicrophone(string? friendlyName) =>
        friendlyName is not null &&
        (friendlyName.Contains(SetupConstants.EndpointBrandName, StringComparison.OrdinalIgnoreCase) ||
         friendlyName.Contains(SetupConstants.MicrophoneEndpointName, StringComparison.OrdinalIgnoreCase));

    public static bool ContainsUnitraBrand(string? text) =>
        text is not null &&
        text.Contains("Unitra", StringComparison.OrdinalIgnoreCase);

    public static bool IsUnitraInfText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (!text.Contains(SetupConstants.HardwareId, StringComparison.OrdinalIgnoreCase))
            return false;

        // Фактический INF Unitra: "Unitra Virtual Audio Cable" + ROOT\VirtualAudioDriver
        // (плюс строки Unitra Speaker / Unitra Microphone). Принимаем и прежний вариант с обоими endpoint-именами.
        return text.Contains(SetupConstants.EndpointBrandName, StringComparison.OrdinalIgnoreCase) ||
               (text.Contains(SetupConstants.SpeakerEndpointName, StringComparison.OrdinalIgnoreCase) &&
                text.Contains(SetupConstants.MicrophoneEndpointName, StringComparison.OrdinalIgnoreCase));
    }
}

public static class StatusClassifier
{
    public static DriverStatusSnapshot Evaluate(
        SystemProbe probe,
        ResourceReport resources,
        bool? signatureValid = null,
        string? signatureDetail = null,
        VirtualCameraSnapshot? virtualCamera = null)
    {
        bool endpointsPair = probe.SpeakerEndpoint && probe.MicrophoneEndpoint;
        bool unitraPackagePresent = probe.DeviceIsUnitra || probe.ServiceIsUnitra || probe.UnitraOemInfs.Count > 0;
        bool installed = endpointsPair;
        bool conflict = !installed && probe.DevicePresent && !probe.DeviceIsUnitra;
        bool repairNeeded = !installed && !conflict && probe.DevicePresent && probe.DeviceIsUnitra;

        return new DriverStatusSnapshot(
            Installed: installed,
            Conflict: conflict,
            DevicePresent: probe.DevicePresent,
            DeviceIsUnitra: probe.DeviceIsUnitra,
            DeviceInstanceId: probe.DeviceInstanceId,
            DeviceStarted: probe.DeviceStarted,
            DeviceProblem: probe.DeviceProblem,
            ServicePresent: probe.ServicePresent,
            ServiceIsUnitra: probe.ServiceIsUnitra,
            Endpoints: new EndpointState(probe.SpeakerEndpoint, probe.MicrophoneEndpoint),
            UnitraOemInfs: probe.UnitraOemInfs,
            UnitraPackagePresent: unitraPackagePresent,
            RepairNeeded: repairNeeded,
            ResourcesValid: resources.IsValid,
            Resources: resources,
            SignatureValid: signatureValid,
            SignatureDetail: signatureDetail,
            PackageName: SetupConstants.PackageName,
            PackageVersion: SetupConstants.PackageVersion,
            Signer: SetupConstants.SignerDisplayName,
            VirtualCamera: virtualCamera ?? VirtualCameraClassifier.NotFound());
    }

    public static InstallDecision DecideInstall(DriverStatusSnapshot status, bool forceReinstall)
    {
        if (!status.ResourcesValid)
            return InstallDecision.ResourceError;
        if (status.Conflict)
            return InstallDecision.Conflict;
        if (status.Installed && !forceReinstall)
            return InstallDecision.AlreadyInstalled;
        return InstallDecision.Proceed;
    }

    public static UninstallDecision DecideUninstall(DriverStatusSnapshot status)
    {
        if (status.Conflict)
            return UninstallDecision.Conflict;
        if (!status.Installed && !status.DevicePresent && !status.UnitraPackagePresent)
            return UninstallDecision.NothingInstalled;
        return UninstallDecision.Proceed;
    }

    public static SetupExitCode StatusExitCode(DriverStatusSnapshot status)
    {
        if (!status.ResourcesValid)
            return SetupExitCode.ResourceError;
        if (status.Conflict)
            return SetupExitCode.Conflict;
        if (status.Installed)
            return SetupExitCode.Success;
        return SetupExitCode.Error;
    }
}
