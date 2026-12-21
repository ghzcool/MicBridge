using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class DeviceRepairPolicyTests
{
    private static DeviceRecord Device(
        string instanceId = @"ROOT\VIRTUALAUDIODRIVER\0001",
        bool isUnitra = true,
        bool started = true,
        uint problem = 0) =>
        new(instanceId, "VirtualAudioDriver", isUnitra, started, problem, "oem199.inf", "Unitra");

    [Fact]
    public void DecideForExistingDevice_NoDevice_CreatesNew()
    {
        Assert.Equal(ExistingDeviceAction.CreateNew, DeviceRepairPolicy.DecideForExistingDevice(null));
    }

    [Theory]
    [InlineData(true, true, 0, ExistingDeviceAction.KeepExisting)]
    [InlineData(true, true, 10, ExistingDeviceAction.RemoveAndRecreate)]
    [InlineData(true, false, 0, ExistingDeviceAction.RemoveAndRecreate)]
    [InlineData(true, false, 10, ExistingDeviceAction.RemoveAndRecreate)]
    [InlineData(false, true, 0, ExistingDeviceAction.KeepExisting)]
    [InlineData(false, true, 10, ExistingDeviceAction.KeepExisting)]
    [InlineData(false, false, 10, ExistingDeviceAction.KeepExisting)]
    public void DecideForExistingDevice_ClassifiesHealthyProblematicAndForeign(
        bool isUnitra, bool started, uint problem, ExistingDeviceAction expected)
    {
        Assert.Equal(expected, DeviceRepairPolicy.DecideForExistingDevice(Device(isUnitra: isUnitra, started: started, problem: problem)));
    }

    [Theory]
    [InlineData(true, true, 10, false, true)]
    [InlineData(true, false, 0, false, true)]
    [InlineData(true, true, 0, false, false)]
    [InlineData(true, true, 10, true, false)]
    [InlineData(false, true, 10, false, false)]
    [InlineData(false, false, 10, false, false)]
    public void ShouldRetryAfterTimeout_OnlyForUnhealthyUnitraWithoutReboot(
        bool isUnitra, bool started, uint problem, bool rebootRequested, bool expected)
    {
        Assert.Equal(
            expected,
            DeviceRepairPolicy.ShouldRetryAfterTimeout(
                Device(isUnitra: isUnitra, started: started, problem: problem),
                rebootRequested));
    }

    [Fact]
    public void ShouldRetryAfterTimeout_NullDevice_IsFalse()
    {
        Assert.False(DeviceRepairPolicy.ShouldRetryAfterTimeout(null, rebootRequested: false));
        Assert.False(DeviceRepairPolicy.ShouldRetryAfterTimeout(null, rebootRequested: true));
    }

    [Fact]
    public void DecideForExistingDevice_Problem10Device0001_IsRemovedAndRecreated()
    {
        var device = Device(@"ROOT\VIRTUALAUDIODRIVER\0001", isUnitra: true, started: true, problem: 10);
        Assert.Equal(ExistingDeviceAction.RemoveAndRecreate, DeviceRepairPolicy.DecideForExistingDevice(device));
        Assert.True(DeviceRepairPolicy.ShouldRetryAfterTimeout(device, rebootRequested: false));
    }

    [Fact]
    public void RepairMessages_AreLocalized()
    {
        TestPaths.WithLanguage("en", () =>
        {
            Assert.Contains("Unhealthy device", Loc.Format("step.repairDevice", "dev"));
            Assert.Contains("Waiting for audio", Loc.Format("step.waitRemoval", 10));
        });
        TestPaths.WithLanguage("ru", () =>
        {
            Assert.Contains("неисправное устройство", Loc.Format("step.repairDevice", "dev"));
            Assert.Contains("Ожидание исчезновения", Loc.Format("step.waitRemoval", 10));
        });
    }
}
