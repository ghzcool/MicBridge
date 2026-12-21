namespace MicBridge.Setup.Core;

public enum ExistingDeviceAction
{
    CreateNew,
    KeepExisting,
    RemoveAndRecreate
}

public static class DeviceRepairPolicy
{
    public static ExistingDeviceAction DecideForExistingDevice(DeviceRecord? device)
    {
        if (device is null)
            return ExistingDeviceAction.CreateNew;

        // Never remove or recreate a foreign device (HWID conflict is handled before install).
        if (!device.IsUnitra)
            return ExistingDeviceAction.KeepExisting;

        if (!device.Started || device.ProblemCode != 0)
            return ExistingDeviceAction.RemoveAndRecreate;

        return ExistingDeviceAction.KeepExisting;
    }

    public static bool ShouldRetryAfterTimeout(DeviceRecord? device, bool rebootRequested)
    {
        if (rebootRequested || device is null || !device.IsUnitra)
            return false;

        return !device.Started || device.ProblemCode != 0;
    }
}
