using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MicBridge.Core;

public sealed record IpCandidate(
    string Address,
    string InterfaceName,
    string Description,
    bool HasGateway,
    bool IsPrivate,
    bool IsVirtual,
    int Metric);

/// <summary>Сбор и выбор LAN-адресов для отображения и QR-кода.</summary>
public static class NetworkAddresses
{
    private static readonly string[] ExcludedTokens =
    {
        "vEthernet", "Hyper-V", "VMware", "VirtualBox", "Tailscale", "ZeroTier",
        "WSL", "Docker", "Loopback", "TAP", "Tun", "VPN", "Bluetooth",
        "Virtual Desktop", "Oculus", "Npcap",
    };

    public static bool IsExcludedName(string? name, string? description)
    {
        string combined = (name ?? string.Empty) + " " + (description ?? string.Empty);
        foreach (string token in ExcludedTokens)
        {
            if (combined.Contains(token, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsPrivate(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        byte[] b = address.GetAddressBytes();
        if (b[0] == 10) return true;
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
        if (b[0] == 192 && b[1] == 168) return true;
        return false;
    }

    public static bool IsLinkLocalOrLoopback(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return true;
        byte[] b = address.GetAddressBytes();
        if (b[0] == 127) return true;                       // loopback
        if (b[0] == 169 && b[1] == 254) return true;        // link-local
        if (b[0] == 0 || b[0] >= 224) return true;          // 0.0.0.0, multicast, broadcast
        return false;
    }

    private static int Score(IpCandidate c)
    {
        int score = 0;
        if (c.HasGateway) score += 4;
        if (c.IsPrivate) score += 2;
        if (c.Address.StartsWith("192.168.", StringComparison.Ordinal)) score += 1;
        return score;
    }

    /// <summary>Фильтрует виртуальные адаптеры, сортирует по предпочтительности; при пустом результате возвращает все адреса с пометкой IsVirtual.</summary>
    public static IReadOnlyList<IpCandidate> SelectCandidates(IEnumerable<IpCandidate> all)
    {
        var list = all.ToList();
        var filtered = list.Where(c => !c.IsVirtual).ToList();
        var source = filtered.Count > 0 ? filtered : list;

        return source
            .GroupBy(c => c.Address, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(Score).ThenBy(c => c.Metric).First())
            .OrderByDescending(Score)
            .ThenBy(c => c.Metric)
            .ThenBy(c => c.Address, StringComparer.Ordinal)
            .ToList();
    }

    public static string? PickBest(IReadOnlyList<IpCandidate> candidates, string? preferredIp)
    {
        if (candidates.Count == 0)
            return null;
        if (!string.IsNullOrWhiteSpace(preferredIp))
        {
            foreach (var c in candidates)
            {
                if (string.Equals(c.Address, preferredIp, StringComparison.OrdinalIgnoreCase))
                    return c.Address;
            }
        }
        return candidates[0].Address;
    }

    /// <summary>Перечисляет все IPv4-адреса активных интерфейсов (кроме loopback/link-local).</summary>
    public static List<IpCandidate> EnumerateAll()
    {
        var result = new List<IpCandidate>();
        NetworkInterface[] interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch
        {
            return result;
        }

        foreach (var nic in interfaces)
        {
            try
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                var props = nic.GetIPProperties();
                bool hasGateway = false;
                foreach (var gw in props.GatewayAddresses)
                {
                    if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !gw.Address.Equals(IPAddress.Any))
                    {
                        hasGateway = true;
                        break;
                    }
                }

                int metric = int.MaxValue;
                try
                {
                    var v4 = props.GetIPv4Properties();
                    if (v4 != null) metric = v4.Index;
                }
                catch
                {
                    // игнорируем интерфейсы без IPv4-свойств
                }

                bool isVirtual = IsExcludedName(nic.Name, nic.Description);

                foreach (var unicast in props.UnicastAddresses)
                {
                    var addr = unicast.Address;
                    if (addr.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    if (IsLinkLocalOrLoopback(addr))
                        continue;
                    if (addr.Equals(IPAddress.Any) || addr.Equals(IPAddress.Broadcast))
                        continue;

                    string ip = addr.ToString();
                    result.Add(new IpCandidate(ip, nic.Name, nic.Description, hasGateway, IsPrivate(ip), isVirtual, metric));
                }
            }
            catch
            {
                // пропускаем проблемный адаптер
            }
        }

        return result;
    }

    public static IReadOnlyList<IpCandidate> GetCandidates() => SelectCandidates(EnumerateAll());
}
