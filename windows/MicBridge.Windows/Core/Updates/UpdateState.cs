using MicBridge.Core.Localization;

namespace MicBridge.Core.Updates;

public enum UpdateUiPhase
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Error,
    Restarting,
}

public sealed record UpdateUiState(
    UpdateUiPhase Phase,
    string? Version = null,
    int Progress = 0,
    UpdateErrorKind ErrorKind = UpdateErrorKind.None,
    string? Detail = null,
    string? ReleaseUrl = null);

public static class UpdateStateMachine
{
    public static UpdateUiState Initial() => new(UpdateUiPhase.Idle);

    public static UpdateUiState BeginCheck() => new(UpdateUiPhase.Checking);

    public static UpdateUiState ApplyCheckResult(UpdateCheckResult result, bool manual)
    {
        if (result == null)
            return manual ? Fail(UpdateErrorKind.InvalidResponse) : Initial();

        switch (result.Kind)
        {
            case UpdateCheckKind.UpToDate:
                return new UpdateUiState(UpdateUiPhase.UpToDate, result.Version);

            case UpdateCheckKind.Available:
                return new UpdateUiState(
                    UpdateUiPhase.Available,
                    result.Plan?.VersionText ?? result.Version,
                    ReleaseUrl: result.Plan?.ReleaseUrl ?? result.ReleaseUrl);

            default:
                if (!manual)
                    return Initial(); // ошибки автопроверки не показываются
                return Fail(
                    result.ErrorKind == UpdateErrorKind.None ? UpdateErrorKind.InvalidResponse : result.ErrorKind,
                    result.Plan?.VersionText ?? result.Version,
                    result.Plan?.ReleaseUrl ?? result.ReleaseUrl);
        }
    }

    public static UpdateUiState BeginDownload(UpdatePlan plan) =>
        new(UpdateUiPhase.Downloading, plan.VersionText, 0, ReleaseUrl: plan.ReleaseUrl);

    public static UpdateUiState WithDownloadProgress(UpdateUiState current, int percent)
    {
        if (current.Phase != UpdateUiPhase.Downloading)
            return current;
        int clamped = Math.Clamp(percent, 0, 100);
        return current with { Progress = clamped };
    }

    public static UpdateUiState Fail(UpdateErrorKind kind, string? version = null, string? releaseUrl = null) =>
        new(
            UpdateUiPhase.Error,
            version,
            ErrorKind: kind == UpdateErrorKind.None ? UpdateErrorKind.InvalidResponse : kind,
            ReleaseUrl: releaseUrl);

    public static UpdateUiState Restarting(string? version = null) =>
        new(UpdateUiPhase.Restarting, version, 100);
}

public static class UpdatePresentation
{
    public static string ErrorKey(UpdateErrorKind kind) => kind switch
    {
        UpdateErrorKind.MissingAsset => L.UpdateErrorMissingAsset,
        UpdateErrorKind.MissingChecksum => L.UpdateErrorChecksum,
        UpdateErrorKind.ChecksumMismatch => L.UpdateErrorChecksum,
        UpdateErrorKind.Download => L.UpdateErrorDownload,
        UpdateErrorKind.DirectoryNotWritable => L.UpdateErrorNotWritable,
        UpdateErrorKind.Install => L.UpdateErrorInstall,
        _ => L.UpdateErrorCheck,
    };

    public static bool OffersReleasePage(UpdateUiState state) =>
        state.Phase == UpdateUiPhase.Error &&
        state.ErrorKind == UpdateErrorKind.DirectoryNotWritable &&
        !string.IsNullOrWhiteSpace(state.ReleaseUrl);
}
