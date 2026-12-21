using System.Diagnostics;
using Microsoft.Win32;

namespace MicBridge.Core;

/// <summary>Абстракция хранилища значений реестра (в тестах подменяется fake-реализацией без реального HKCU).</summary>
public interface IRegistryValueStore
{
    string? GetValue(string keyPath, string valueName);
    bool SetValue(string keyPath, string valueName, string value);
    bool DeleteValue(string keyPath, string valueName);
}

/// <summary>Реальное хранилище HKCU\Software\Microsoft\Windows\CurrentVersion\Run.</summary>
public sealed class WindowsRunRegistryStore : IRegistryValueStore
{
    public string? GetValue(string keyPath, string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
        return key?.GetValue(valueName) as string;
    }

    public bool SetValue(string keyPath, string valueName, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        if (key == null)
            return false;
        key.SetValue(valueName, value, RegistryValueKind.String);
        return true;
    }

    public bool DeleteValue(string keyPath, string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
        if (key == null)
            return true;
        key.DeleteValue(valueName, throwOnMissingValue: false);
        return true;
    }
}

/// <summary>
/// Управление автозапуском MicBridge с Windows через значение <c>MicBridge</c> в
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> (команда — полный путь к exe в кавычках).
/// Ошибки реестра не выбрасываются наружу: метод возвращает false и пишет предупреждение в журнал.
/// </summary>
public sealed class AutostartManager
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "MicBridge";

    private readonly IRegistryValueStore _store;
    private readonly Func<string?> _executablePathProvider;

    public AutostartManager(IRegistryValueStore? store = null, Func<string?>? executablePathProvider = null)
    {
        _store = store ?? new WindowsRunRegistryStore();
        _executablePathProvider = executablePathProvider ?? ResolveExecutablePath;
    }

    public static string? ResolveExecutablePath()
    {
        try
        {
            string? path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path))
                return path;
            return Process.GetCurrentProcess().MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    public static string BuildCommand(string executablePath) => "\"" + executablePath + "\"";

    public string? CurrentCommand
    {
        get
        {
            try
            {
                string? path = _executablePathProvider();
                return string.IsNullOrWhiteSpace(path) ? null : BuildCommand(path);
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Команда в значении автозапуска или null, если значения нет/ошибка чтения.</summary>
    public string? GetCommand()
    {
        try
        {
            return _store.GetValue(RunKeyPath, ValueName);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Автозапуск: не удалось прочитать HKCU\\{RunKeyPath}\\{ValueName}: {ex.Message}");
            return null;
        }
    }

    public bool IsEnabled()
    {
        string? command = GetCommand();
        return !string.IsNullOrWhiteSpace(command);
    }

    /// <summary>Создаёт/удаляет значение автозапуска. Ошибки не бросает; при ошибке возвращает false.</summary>
    public bool Apply(bool enabled)
    {
        try
        {
            if (enabled)
            {
                string? executablePath = _executablePathProvider();
                if (string.IsNullOrWhiteSpace(executablePath))
                {
                    AppLog.Warn("Автозапуск: не удалось определить путь к MicBridge.exe");
                    return false;
                }

                string command = BuildCommand(executablePath);
                bool ok = _store.SetValue(RunKeyPath, ValueName, command);
                if (ok)
                    AppLog.Info($"Автозапуск: значение HKCU\\{RunKeyPath}\\{ValueName} установлено: {command}");
                else
                    AppLog.Warn($"Автозапуск: не удалось записать HKCU\\{RunKeyPath}\\{ValueName}");
                return ok;
            }

            bool deleted = _store.DeleteValue(RunKeyPath, ValueName);
            if (deleted)
                AppLog.Info($"Автозапуск: значение HKCU\\{RunKeyPath}\\{ValueName} удалено");
            else
                AppLog.Warn($"Автозапуск: не удалось удалить HKCU\\{RunKeyPath}\\{ValueName}");
            return deleted;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Автозапуск: ошибка обращения к реестру: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }
}
