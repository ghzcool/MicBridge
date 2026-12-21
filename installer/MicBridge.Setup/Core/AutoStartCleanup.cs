using Microsoft.Win32;

namespace MicBridge.Setup.Core;

public enum StartupCleanupResult
{
    Deleted,
    NotFound,
    Failed
}

public interface IStartupRegistry
{
    StartupCleanupResult DeleteRunValue(string valueName);
}

public sealed class HkcuRunRegistry : IStartupRegistry
{
    public const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public StartupCleanupResult DeleteRunValue(string valueName)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, writable: true);
            if (key is null)
                return StartupCleanupResult.NotFound;

            object? existing = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (existing is null)
                return StartupCleanupResult.NotFound;

            key.DeleteValue(valueName, throwOnMissingValue: false);
            return StartupCleanupResult.Deleted;
        }
        catch (Exception ex)
        {
            SetupLog.Warn($"Autostart cleanup failed for HKCU\\{RunSubKeyPath}\\{valueName}: {ex.Message}");
            return StartupCleanupResult.Failed;
        }
    }
}

public static class AutoStartCleanup
{
    public const string RunKeyPath = HkcuRunRegistry.RunSubKeyPath;
    public const string ValueName = "MicBridge";

    public static StartupCleanupResult Remove(IStartupRegistry? registry = null)
    {
        IStartupRegistry store = registry ?? new HkcuRunRegistry();
        try
        {
            StartupCleanupResult result = store.DeleteRunValue(ValueName);
            switch (result)
            {
                case StartupCleanupResult.Deleted:
                    SetupLog.Info($"Autostart value removed: HKCU\\{RunKeyPath}\\{ValueName}");
                    break;
                case StartupCleanupResult.NotFound:
                    SetupLog.Info($"Autostart value not present: HKCU\\{RunKeyPath}\\{ValueName}");
                    break;
                default:
                    SetupLog.Warn($"Autostart value cleanup failed (ignored): HKCU\\{RunKeyPath}\\{ValueName}");
                    break;
            }
            return result;
        }
        catch (Exception ex)
        {
            SetupLog.Warn($"Autostart cleanup failed (ignored) for HKCU\\{RunKeyPath}\\{ValueName}: {ex.Message}");
            return StartupCleanupResult.Failed;
        }
    }
}
