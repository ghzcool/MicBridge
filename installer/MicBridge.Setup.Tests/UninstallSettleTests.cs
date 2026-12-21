using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class UninstallSettleTests
{
    private static UninstallAudioResiduals Residuals(
        bool installed = false,
        bool endpoints = false,
        bool devicePresent = false,
        bool deviceIsUnitra = false,
        int oemInfs = 0,
        bool serviceLeft = false) =>
        new(installed, endpoints, devicePresent, deviceIsUnitra, oemInfs, serviceLeft);

    [Fact]
    public void WaitUntilSettled_EndpointsDisappearAfterNPolls_ReturnsSettledAndSuccess()
    {
        var sequence = new[]
        {
            Residuals(installed: true, endpoints: true, devicePresent: true, deviceIsUnitra: true, oemInfs: 1, serviceLeft: true),
            Residuals(endpoints: true, devicePresent: true, deviceIsUnitra: true, serviceLeft: true),
            Residuals(serviceLeft: true)
        };
        int calls = 0;
        var delays = new List<int>();

        SettleWaitResult<UninstallAudioResiduals> result = UninstallAudioSettle.WaitUntilSettled(
            probe: () => sequence[Math.Min(calls++, sequence.Length - 1)],
            hasLeftovers: r => r.AudioLeftovers,
            timeoutMs: 2000,
            pollIntervalMs: 250,
            delay: delays.Add);

        Assert.True(result.Settled);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3, calls);
        Assert.Equal(new[] { 250, 250 }, delays);
        Assert.False(result.Last.AudioLeftovers);
        Assert.True(result.Last.ServiceLeft);

        OutcomeKind kind = UninstallAudioSettle.DecideAudioUninstallOutcome(result.Settled, reboot: false);
        Assert.Equal(OutcomeKind.UninstallSuccess, kind);
        Assert.Equal(0, SetupOutcome.Create(kind).Code);
    }

    [Fact]
    public void WaitUntilSettled_LeftoversRemainUntilTimeout_ReturnsUnsettledAndError()
    {
        var leftovers = Residuals(installed: true, endpoints: true, devicePresent: true, deviceIsUnitra: true, oemInfs: 1, serviceLeft: true);
        int calls = 0;
        var delays = new List<int>();

        SettleWaitResult<UninstallAudioResiduals> result = UninstallAudioSettle.WaitUntilSettled(
            probe: () =>
            {
                calls++;
                return leftovers;
            },
            hasLeftovers: r => r.AudioLeftovers,
            timeoutMs: 1000,
            pollIntervalMs: 250,
            delay: delays.Add);

        Assert.False(result.Settled);
        Assert.Equal(5, result.Attempts); // 1000 / 250 + 1
        Assert.Equal(5, calls);
        Assert.Equal(new[] { 250, 250, 250, 250 }, delays);
        Assert.True(result.Last.AudioLeftovers);

        OutcomeKind kind = UninstallAudioSettle.DecideAudioUninstallOutcome(result.Settled, reboot: false);
        Assert.Equal(OutcomeKind.UninstallError, kind);
        Assert.Equal(22, SetupOutcome.Create(kind, "endpoints still active").Code);
    }

    [Fact]
    public void Residuals_ServiceLeftOnly_IsNotAnError()
    {
        var residuals = Residuals(serviceLeft: true);
        Assert.False(residuals.AudioLeftovers);

        int calls = 0;
        SettleWaitResult<UninstallAudioResiduals> result = UninstallAudioSettle.WaitUntilSettled(
            probe: () =>
            {
                calls++;
                return residuals;
            },
            hasLeftovers: r => r.AudioLeftovers,
            timeoutMs: 1000,
            pollIntervalMs: 250,
            delay: _ => throw new InvalidOperationException("delay must not be called when already settled"));

        Assert.True(result.Settled);
        Assert.Equal(1, result.Attempts);
        Assert.Equal(1, calls);
        Assert.True(result.Last.ServiceLeft);
        Assert.Equal(OutcomeKind.UninstallSuccess, UninstallAudioSettle.DecideAudioUninstallOutcome(true, reboot: false));
        Assert.Equal(0, SetupOutcome.Create(OutcomeKind.UninstallSuccess).Code);
    }

    [Theory]
    [InlineData(false, false, false, false, 0, false)]
    [InlineData(true, false, false, false, 0, true)]
    [InlineData(false, true, false, false, 0, true)]
    [InlineData(false, false, true, true, 0, true)]
    [InlineData(false, false, true, false, 0, false)]
    [InlineData(false, false, false, false, 1, true)]
    public void AudioLeftovers_MatchesExpectedSignals(
        bool installed, bool endpoints, bool devicePresent, bool deviceIsUnitra, int oemInfs, bool expected)
    {
        var residuals = Residuals(installed, endpoints, devicePresent, deviceIsUnitra, oemInfs, serviceLeft: true);
        Assert.Equal(expected, residuals.AudioLeftovers);
    }

    [Fact]
    public void FromSnapshot_UsesAudioSignalsAndIgnoresServiceOnly()
    {
        ResourceReport resources = EmbeddedResources.Verify();
        var serviceOnly = new SystemProbe(
            DevicePresent: false,
            DeviceIsUnitra: false,
            DeviceInstanceId: null,
            DeviceStarted: false,
            DeviceProblem: 0,
            ServicePresent: true,
            ServiceIsUnitra: true,
            ServiceImagePath: null,
            SpeakerEndpoint: false,
            MicrophoneEndpoint: false,
            UnitraOemInfs: Array.Empty<string>());
        DriverStatusSnapshot serviceStatus = StatusClassifier.Evaluate(serviceOnly, resources);
        UninstallAudioResiduals serviceResiduals = UninstallAudioResiduals.From(serviceStatus, 0);
        Assert.False(serviceResiduals.AudioLeftovers);
        Assert.True(serviceResiduals.ServiceLeft);

        var devicePresent = serviceOnly with
        {
            DevicePresent = true,
            DeviceIsUnitra = true,
            DeviceInstanceId = @"ROOT\VIRTUALAUDIODRIVER\0000"
        };
        DriverStatusSnapshot deviceStatus = StatusClassifier.Evaluate(devicePresent, resources);
        UninstallAudioResiduals deviceResiduals = UninstallAudioResiduals.From(deviceStatus, 0);
        Assert.True(deviceResiduals.AudioLeftovers);
        Assert.True(deviceResiduals.DevicePresent);
        Assert.True(deviceResiduals.DeviceIsUnitra);
    }

    [Theory]
    [InlineData(true, false, OutcomeKind.UninstallSuccess, 0)]
    [InlineData(true, true, OutcomeKind.UninstallRebootRequired, 10)]
    [InlineData(false, false, OutcomeKind.UninstallError, 22)]
    [InlineData(false, true, OutcomeKind.UninstallRebootRequired, 10)]
    public void DecideAudioUninstallOutcome_MapsExitCodes(
        bool settled, bool reboot, OutcomeKind expectedKind, int expectedCode)
    {
        OutcomeKind kind = UninstallAudioSettle.DecideAudioUninstallOutcome(settled, reboot);
        Assert.Equal(expectedKind, kind);
        Assert.Equal(expectedCode, SetupOutcome.Create(kind, "detail").Code);
    }

    [Fact]
    public void DefaultTiming_IsTenSecondsWithSubSecondPolling()
    {
        Assert.Equal(10000, UninstallAudioSettle.DefaultTimeoutMs);
        Assert.InRange(UninstallAudioSettle.DefaultPollIntervalMs, 250, 500);
    }
}
