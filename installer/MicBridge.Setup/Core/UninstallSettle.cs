namespace MicBridge.Setup.Core;

public sealed record UninstallAudioResiduals(
    bool Installed,
    bool EndpointsPair,
    bool DevicePresent,
    bool DeviceIsUnitra,
    int LeftoverOemInfCount,
    bool ServiceLeft)
{
    public bool AudioLeftovers =>
        Installed ||
        EndpointsPair ||
        LeftoverOemInfCount > 0 ||
        (DevicePresent && DeviceIsUnitra);

    public static UninstallAudioResiduals From(DriverStatusSnapshot status, int leftoverOemInfCount) =>
        new(
            status.Installed,
            status.Endpoints.Pair,
            status.DevicePresent,
            status.DeviceIsUnitra,
            leftoverOemInfCount,
            status.ServicePresent && status.ServiceIsUnitra);
}

public sealed record SettleWaitResult<T>(bool Settled, T Last, int Attempts);

public static class UninstallAudioSettle
{
    public const int DefaultTimeoutMs = 10000;
    public const int DefaultPollIntervalMs = 400;

    public static SettleWaitResult<T> WaitUntilSettled<T>(
        Func<T> probe,
        Func<T, bool> hasLeftovers,
        int timeoutMs = DefaultTimeoutMs,
        int pollIntervalMs = DefaultPollIntervalMs,
        Action<int>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(hasLeftovers);

        int interval = Math.Max(1, pollIntervalMs);
        int maxAttempts = Math.Max(1, timeoutMs / interval + 1);
        Action<int> wait = delay ?? Thread.Sleep;

        T last = probe();
        for (int attempt = 1; ; attempt++)
        {
            if (!hasLeftovers(last))
                return new SettleWaitResult<T>(true, last, attempt);
            if (attempt >= maxAttempts)
                return new SettleWaitResult<T>(false, last, attempt);
            wait(interval);
            last = probe();
        }
    }

    public static OutcomeKind DecideAudioUninstallOutcome(bool settled, bool reboot) =>
        reboot
            ? OutcomeKind.UninstallRebootRequired
            : settled
                ? OutcomeKind.UninstallSuccess
                : OutcomeKind.UninstallError;
}
