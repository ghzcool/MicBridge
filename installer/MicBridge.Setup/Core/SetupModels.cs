namespace MicBridge.Setup.Core;

public enum SetupExitCode
{
    Success = 0,
    Error = 1,
    RebootRequired = 10,
    Conflict = 20,
    ResourceError = 21,
    InstallError = 22
}

public enum OutcomeKind
{
    Success,
    AlreadyInstalled,
    RebootRequired,
    Conflict,
    ResourceError,
    InstallError,
    UninstallSuccess,
    UninstallNotInstalled,
    UninstallRebootRequired,
    UninstallError,
    NotAdministrator,
    UnexpectedError
}

public static class OutcomeCodes
{
    public static SetupExitCode ToExitCode(OutcomeKind kind) => kind switch
    {
        OutcomeKind.Success => SetupExitCode.Success,
        OutcomeKind.AlreadyInstalled => SetupExitCode.Success,
        OutcomeKind.UninstallSuccess => SetupExitCode.Success,
        OutcomeKind.UninstallNotInstalled => SetupExitCode.Success,
        OutcomeKind.RebootRequired => SetupExitCode.RebootRequired,
        OutcomeKind.UninstallRebootRequired => SetupExitCode.RebootRequired,
        OutcomeKind.Conflict => SetupExitCode.Conflict,
        OutcomeKind.ResourceError => SetupExitCode.ResourceError,
        OutcomeKind.InstallError => SetupExitCode.InstallError,
        OutcomeKind.UninstallError => SetupExitCode.InstallError,
        OutcomeKind.NotAdministrator => SetupExitCode.Error,
        OutcomeKind.UnexpectedError => SetupExitCode.Error,
        _ => SetupExitCode.Error
    };

    public static string MessageKey(OutcomeKind kind) => kind switch
    {
        OutcomeKind.Success => "msg.install.success",
        OutcomeKind.AlreadyInstalled => "msg.install.alreadyInstalled",
        OutcomeKind.RebootRequired => "msg.install.reboot",
        OutcomeKind.Conflict => "msg.conflict",
        OutcomeKind.ResourceError => "msg.resourceError",
        OutcomeKind.InstallError => "msg.install.error",
        OutcomeKind.UninstallSuccess => "msg.uninstall.success",
        OutcomeKind.UninstallNotInstalled => "msg.uninstall.notInstalled",
        OutcomeKind.UninstallRebootRequired => "msg.uninstall.reboot",
        OutcomeKind.UninstallError => "msg.uninstall.error",
        OutcomeKind.NotAdministrator => "msg.notAdmin",
        OutcomeKind.UnexpectedError => "msg.unexpected",
        _ => "msg.unexpected"
    };

    public static bool RequiresDetail(OutcomeKind kind) => kind switch
    {
        OutcomeKind.InstallError => true,
        OutcomeKind.UninstallError => true,
        OutcomeKind.UnexpectedError => true,
        _ => false
    };
}

public sealed record SetupOutcome(OutcomeKind Kind, string Message, string? Detail, string? Warning = null)
{
    public SetupExitCode ExitCode => OutcomeCodes.ToExitCode(Kind);
    public int Code => (int)ExitCode;

    public static SetupOutcome Create(OutcomeKind kind, string? detail = null)
    {
        string key = OutcomeCodes.MessageKey(kind);
        string? cleanDetail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        string message;
        if (OutcomeCodes.RequiresDetail(kind))
            message = Loc.Format(key, cleanDetail ?? Loc.T("common.unknownError"));
        else
            message = Loc.T(key);
        return new SetupOutcome(kind, message, cleanDetail);
    }
}

public sealed record EndpointState(bool UnitraSpeaker, bool UnitraMicrophone)
{
    public bool Pair => UnitraSpeaker && UnitraMicrophone;
}

public sealed record SystemProbe(
    bool DevicePresent,
    bool DeviceIsUnitra,
    string? DeviceInstanceId,
    bool DeviceStarted,
    uint DeviceProblem,
    bool ServicePresent,
    bool ServiceIsUnitra,
    string? ServiceImagePath,
    bool SpeakerEndpoint,
    bool MicrophoneEndpoint,
    IReadOnlyList<string> UnitraOemInfs);

public sealed record DriverStatusSnapshot(
    bool Installed,
    bool Conflict,
    bool DevicePresent,
    bool DeviceIsUnitra,
    string? DeviceInstanceId,
    bool DeviceStarted,
    uint DeviceProblem,
    bool ServicePresent,
    bool ServiceIsUnitra,
    EndpointState Endpoints,
    IReadOnlyList<string> UnitraOemInfs,
    bool UnitraPackagePresent,
    bool RepairNeeded,
    bool ResourcesValid,
    ResourceReport Resources,
    bool? SignatureValid,
    string? SignatureDetail,
    string PackageName,
    string PackageVersion,
    string Signer,
    VirtualCameraSnapshot VirtualCamera)
{
    public SetupExitCode StatusExitCode => StatusClassifier.StatusExitCode(this);
}

public sealed record DeviceRecord(
    string InstanceId,
    string? ServiceName,
    bool IsUnitra,
    bool Started,
    uint ProblemCode,
    string? InfName,
    string? Manufacturer);

public sealed record InventoryProbe(
    bool DevicePresent,
    bool DeviceIsUnitra,
    string? InstanceId,
    bool Started,
    uint ProblemCode,
    bool ServicePresent,
    bool ServiceIsUnitra,
    string? ServiceImagePath,
    IReadOnlyList<DeviceRecord> Devices,
    IReadOnlyList<string> UnitraOemInfs);

public sealed record EndpointProbe(bool Speaker, bool Microphone)
{
    public bool Pair => Speaker && Microphone;
}
