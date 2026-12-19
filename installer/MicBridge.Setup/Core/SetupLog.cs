using System.Text;

namespace MicBridge.Setup.Core;

public static class SetupLog
{
    private static readonly object Sync = new();
    private static string? _path;
    private static bool _resolved;

    public static string LogPath
    {
        get
        {
            lock (Sync)
                return ResolvePath();
        }
    }

    public static void Initialize()
    {
        lock (Sync)
        {
            _resolved = false;
            _path = null;
            ResolvePath();
        }
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message) => Write("ERROR", message);

    public static void Error(string message, Exception ex) =>
        Write("ERROR", $"{message}: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex}");

    private static void Write(string level, string message)
    {
        try
        {
            string path;
            lock (Sync)
                path = ResolvePath();

            string clean = (message ?? string.Empty)
                .Replace("\r\n", " | ")
                .Replace('\n', ' ')
                .Replace('\r', ' ');
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {clean}{Environment.NewLine}";

            lock (Sync)
            {
                try
                {
                    File.AppendAllText(path, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                }
                catch
                {
                    // Logging must never break the setup workflow.
                }
            }
        }
        catch
        {
            // Never throw from logging.
        }
    }

    private static string ResolvePath()
    {
        if (_resolved && _path is not null)
            return _path;

        _resolved = true;
        string? overridePath = Environment.GetEnvironmentVariable("MICBRIDGE_SETUP_LOG");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            string full = Path.GetFullPath(overridePath.Trim());
            if (TryPrepare(full))
            {
                _path = full;
                return _path;
            }
        }

        try
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(local))
            {
                string dir = Path.Combine(local, SetupConstants.LogRelativeDir);
                string candidate = Path.Combine(dir, SetupConstants.LogFileName);
                if (TryPrepare(candidate))
                {
                    _path = candidate;
                    return _path;
                }
            }
        }
        catch
        {
            // Fall back to %TEMP%.
        }

        try
        {
            string tempCandidate = Path.Combine(Path.GetTempPath(), SetupConstants.LogFileName);
            if (TryPrepare(tempCandidate))
            {
                _path = tempCandidate;
                return _path;
            }
            _path = tempCandidate;
            return _path;
        }
        catch
        {
            _path = Path.Combine(Environment.CurrentDirectory, SetupConstants.LogFileName);
            return _path;
        }
    }

    private static bool TryPrepare(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            using (File.Open(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            {
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
