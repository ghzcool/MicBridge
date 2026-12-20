using System.Text;

namespace MicBridge.Core.Updates;

public sealed record UpdateApplyScriptOptions(
    string TargetDirectory,
    int ProcessId,
    string ErrorLogDirectory,
    string ErrorLogPath,
    string ExeName = UpdatePlanner.AppExeAssetName,
    string SetupName = UpdatePlanner.SetupAssetName);

public static class UpdateApplyScriptBuilder
{
    /// <summary>
    /// Генерирует apply-update.cmd: ждёт завершения PID, копирует новые MicBridge.exe/MicBridge.Setup.exe
    /// рядом с текущим exe, запускает обновлённый exe и удаляет скрипт; при ошибке копирования пишет лог
    /// и запускает старый exe. Файлы-источники лежат в каталоге скрипта (%~dp0).
    /// </summary>
    public static string Build(UpdateApplyScriptOptions options)
    {
        if (options == null)
            throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrWhiteSpace(options.TargetDirectory))
            throw new ArgumentException("TargetDirectory is required", nameof(options));
        if (string.IsNullOrWhiteSpace(options.ErrorLogDirectory) || string.IsNullOrWhiteSpace(options.ErrorLogPath))
            throw new ArgumentException("Error log paths are required", nameof(options));
        if (options.ProcessId <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "ProcessId must be positive");
        if (string.IsNullOrWhiteSpace(options.ExeName) || string.IsNullOrWhiteSpace(options.SetupName))
            throw new ArgumentException("File names are required", nameof(options));

        string target = Escape(options.TargetDirectory.TrimEnd('\\', '/'));
        string logDir = Escape(options.ErrorLogDirectory.TrimEnd('\\', '/'));
        string log = Escape(options.ErrorLogPath);
        string exe = Escape(options.ExeName);
        string setup = Escape(options.SetupName);

        var sb = new StringBuilder();
        sb.Append("@echo off\r\n");
        sb.Append("setlocal EnableExtensions\r\n");
        sb.Append("set \"SRC=%~dp0\"\r\n");
        sb.Append($"set \"DST={target}\"\r\n");
        sb.Append($"set \"PID={options.ProcessId}\"\r\n");
        sb.Append($"set \"LOGDIR={logDir}\"\r\n");
        sb.Append($"set \"LOG={log}\"\r\n");
        sb.Append($"set \"EXE={exe}\"\r\n");
        sb.Append($"set \"SETUP={setup}\"\r\n");
        sb.Append(":wait\r\n");
        sb.Append("tasklist /FI \"PID eq %PID%\" /NH 2>nul | find /I \"%PID%\" >nul\r\n");
        sb.Append("if not errorlevel 1 (\r\n");
        sb.Append("  ping -n 2 127.0.0.1 >nul\r\n");
        sb.Append("  goto wait\r\n");
        sb.Append(")\r\n");
        sb.Append("copy /Y \"%SRC%%EXE%\" \"%DST%\\%EXE%\" >nul\r\n");
        sb.Append("if errorlevel 1 goto fail\r\n");
        sb.Append("if exist \"%SRC%%SETUP%\" (\r\n");
        sb.Append("  copy /Y \"%SRC%%SETUP%\" \"%DST%\\%SETUP%\" >nul\r\n");
        sb.Append("  if errorlevel 1 goto fail\r\n");
        sb.Append(")\r\n");
        sb.Append("start \"\" \"%DST%\\%EXE%\"\r\n");
        sb.Append("del /F /Q \"%~f0\" >nul 2>nul\r\n");
        sb.Append("exit /b 0\r\n");
        sb.Append(":fail\r\n");
        sb.Append("if not exist \"%LOGDIR%\" mkdir \"%LOGDIR%\" >nul 2>nul\r\n");
        sb.Append(">>\"%LOG%\" echo [%DATE% %TIME%] MicBridge update failed: could not copy files.\r\n");
        sb.Append(">>\"%LOG%\" echo Source: %SRC%\r\n");
        sb.Append(">>\"%LOG%\" echo Target: %DST%\r\n");
        sb.Append("start \"\" \"%DST%\\%EXE%\"\r\n");
        sb.Append("del /F /Q \"%~f0\" >nul 2>nul\r\n");
        sb.Append("exit /b 1\r\n");
        return sb.ToString();
    }

    private static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
            throw new ArgumentException("Path contains unsupported characters for batch script");
        return value.Replace("%", "%%");
    }
}

public static class UpdateInstallIo
{
    public static bool IsDirectoryWritable(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return false;
        string probe = Path.Combine(directory, ".micbridge-write-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
            }
            File.Delete(probe);
            return true;
        }
        catch
        {
            try { if (File.Exists(probe)) File.Delete(probe); } catch { }
            return false;
        }
    }

    public static string EnsureLogDirectory(string errorLogPath)
    {
        string? dir = Path.GetDirectoryName(errorLogPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        return dir ?? string.Empty;
    }
}
