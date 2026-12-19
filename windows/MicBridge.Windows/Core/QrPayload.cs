using System.Globalization;
using MicBridge.Core.Localization;

namespace MicBridge.Core;

/// <summary>Формат QR-строки подключения MicBridge v1: micbridge://connect?ip=...&amp;port=...&amp;v=1.</summary>
public static class QrPayload
{
    public const string Scheme = "micbridge";
    public const string ConnectHost = "connect";

    public static string Build(string ip, int port)
    {
        if (string.IsNullOrWhiteSpace(ip))
            throw new ArgumentException("IP не задан", nameof(ip));
        if (port < 1 || port > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "Порт должен быть в диапазоне 1–65535");

        string escapedIp = Uri.EscapeDataString(ip.Trim());
        string portText = port.ToString(CultureInfo.InvariantCulture);
        return $"{Scheme}://{ConnectHost}?ip={escapedIp}&port={portText}&v=1";
    }

    /// <summary>Разбор строки QR (micbridge://... или упрощённой IP:PORT) по правилам docs/protocol.md.</summary>
    public static bool TryParse(string? text, out string ip, out int port, out string error)
    {
        ip = string.Empty;
        port = AppInfo.DefaultPort;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = Loc.T(L.QrErrEmpty);
            return false;
        }

        text = text.Trim();

        if (!text.Contains("://", StringComparison.Ordinal))
        {
            int colon = text.LastIndexOf(':');
            if (colon <= 0 || colon == text.Length - 1)
            {
                error = Loc.T(L.QrErrFormat);
                return false;
            }

            string hostPart = text.Substring(0, colon).Trim();
            string portPart = text.Substring(colon + 1).Trim();
            if (hostPart.Length == 0)
            {
                error = Loc.T(L.QrErrNoHost);
                return false;
            }
            if (!int.TryParse(portPart, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedPort) ||
                parsedPort < 1 || parsedPort > 65535)
            {
                error = Loc.T(L.QrErrPortRange);
                return false;
            }

            ip = hostPart;
            port = parsedPort;
            return true;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase))
        {
            error = Loc.T(L.QrErrScheme);
            return false;
        }

        if (!string.Equals(uri.Host, ConnectHost, StringComparison.OrdinalIgnoreCase))
        {
            error = Loc.T(L.QrErrAction);
            return false;
        }

        string? ipParam = null;
        string? portParam = null;
        string? versionParam = null;

        foreach (string pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            string key = eq >= 0 ? pair.Substring(0, eq) : pair;
            string value = eq >= 0 ? pair.Substring(eq + 1) : string.Empty;
            key = Uri.UnescapeDataString(key);
            value = Uri.UnescapeDataString(value.Replace('+', ' '));

            switch (key)
            {
                case "ip":
                    ipParam = value;
                    break;
                case "port":
                    portParam = value;
                    break;
                case "v":
                    versionParam = value;
                    break;
            }
        }

        if (!string.IsNullOrEmpty(versionParam) && versionParam != "1")
        {
            error = Loc.T(L.QrErrVersion);
            return false;
        }

        if (string.IsNullOrWhiteSpace(ipParam))
        {
            error = Loc.T(L.QrErrNoIp);
            return false;
        }

        if (portParam != null)
        {
            if (!int.TryParse(portParam, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedPort) ||
                parsedPort < 1 || parsedPort > 65535)
            {
                error = Loc.T(L.QrErrPortRange);
                return false;
            }
            port = parsedPort;
        }
        else
        {
            port = AppInfo.DefaultPort;
        }

        ip = ipParam.Trim();
        return true;
    }
}
