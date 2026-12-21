using System.Net;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MicBridge.Core;

public sealed class AppSettings
{
    public int Port { get; set; } = AppInfo.DefaultPort;
    public string? PreferredIp { get; set; }
    public bool StartWithWindows { get; set; }

    public static bool IsValidPort(int port) => port >= AppInfo.MinPort && port <= AppInfo.MaxPort;

    public static bool IsValidIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return false;
        return IPAddress.TryParse(ip.Trim(), out var addr) && addr.AddressFamily == AddressFamily.InterNetwork;
    }
}

/// <summary>Хранение настроек в %APPDATA%\MicBridge\settings.json.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string FilePath { get; }

    public SettingsStore(string? directory = null)
    {
        directory ??= ResolveDefaultDirectory();
        FilePath = Path.Combine(directory, "settings.json");
    }

    /// <summary>Каталог настроек: %APPDATA%\MicBridge; диагностическое переопределение — переменная MICBRIDGE_SETTINGS_DIR.</summary>
    private static string ResolveDefaultDirectory()
    {
        string? overrideDir = Environment.GetEnvironmentVariable("MICBRIDGE_SETTINGS_DIR")?.Trim();
        if (!string.IsNullOrEmpty(overrideDir))
            return overrideDir;
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MicBridge");
    }

    public AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (!File.Exists(FilePath))
                return settings;

            string json = File.ReadAllText(FilePath);
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return settings;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, "port", StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.Number &&
                        prop.Value.TryGetInt32(out int port) &&
                        AppSettings.IsValidPort(port))
                    {
                        settings.Port = port;
                    }
                }
                else if (string.Equals(prop.Name, "preferredIp", StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string? ip = prop.Value.GetString();
                        if (AppSettings.IsValidIp(ip))
                            settings.PreferredIp = ip!.Trim();
                    }
                }
                else if (string.Equals(prop.Name, "startWithWindows", StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.True)
                        settings.StartWithWindows = true;
                    else if (prop.Value.ValueKind == JsonValueKind.False)
                        settings.StartWithWindows = false;
                }
            }

            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    /// <summary>Атомарная запись через временный файл. Ошибки не бросает (возвращает false).</summary>
    public bool Save(AppSettings settings)
    {
        try
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, WriteOptions);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
