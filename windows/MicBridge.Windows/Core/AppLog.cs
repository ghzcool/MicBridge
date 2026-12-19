using System.Text;

namespace MicBridge.Core;

public enum LogLevel
{
    Info,
    Warn,
    Error,
}

/// <summary>Текстовый журнал в %LOCALAPPDATA%\MicBridge\logs\micbridge.log с ротацией при превышении 1 МБ.</summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private static string? _filePath;
    private static long _maxFileBytes = 1024 * 1024;

    public static string? FilePath => _filePath;

    public static string DefaultLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MicBridge", "logs", "micbridge.log");

    public static void Initialize(string? filePath = null, long maxFileBytes = 1024 * 1024)
    {
        lock (Gate)
        {
            _filePath = filePath ?? DefaultLogPath;
            _maxFileBytes = maxFileBytes;
            try
            {
                string? dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
            }
            catch
            {
                // журнал недоступен — пишем молча в никуда
            }
        }
    }

    public static void Info(string message) => Write(LogLevel.Info, message);
    public static void Warn(string message) => Write(LogLevel.Warn, message);
    public static void Error(string message) => Write(LogLevel.Error, message);

    public static void Write(LogLevel level, string message)
    {
        lock (Gate)
        {
            if (string.IsNullOrEmpty(_filePath))
                return;

            try
            {
                var fi = new FileInfo(_filePath);
                if (fi.Exists && fi.Length > _maxFileBytes)
                {
                    string old = _filePath + ".old";
                    try { if (File.Exists(old)) File.Delete(old); } catch { }
                    try { File.Move(_filePath, old, overwrite: true); } catch { }
                }

                string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{LevelText(level)}] {message.Replace("\r", " ").Replace("\n", " | ")}{Environment.NewLine}";
                File.AppendAllText(_filePath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            }
            catch
            {
                // запись журнала не должна ронять приложение
            }
        }
    }

    private static string LevelText(LogLevel level) => level switch
    {
        LogLevel.Info => "INFO",
        LogLevel.Warn => "WARN",
        LogLevel.Error => "ERROR",
        _ => "INFO",
    };
}
