using System.Net;
using MicBridge.Core;

namespace MicBridge.Tests;

public class NetworkAddressesTests
{
    private static IpCandidate C(string ip, bool hasGateway = false, bool isVirtual = false, int metric = 10, string name = "Ethernet") =>
        new(ip, name, name, hasGateway, NetworkAddresses.IsPrivate(ip), isVirtual, metric);

    [Theory]
    [InlineData("192.168.1.35", true)]
    [InlineData("192.168.0.1", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("10.255.255.254", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.255", true)]
    [InlineData("172.15.0.1", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("169.254.1.1", false)]
    [InlineData("not-an-ip", false)]
    [InlineData("", false)]
    public void IsPrivate_ClassifiesAddresses(string ip, bool expected)
    {
        Assert.Equal(expected, NetworkAddresses.IsPrivate(ip));
    }

    [Theory]
    [InlineData("Ethernet 2", "Realtek PCIe GbE Family Controller", false)]
    [InlineData("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", false)]
    [InlineData("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", true)]
    [InlineData("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter", true)]
    [InlineData("VMware Network Adapter VMnet8", "VMware Virtual Ethernet Adapter for VMnet8", true)]
    [InlineData("VirtualBox Host-Only Network", "VirtualBox Host-Only Ethernet Adapter", true)]
    [InlineData("Tailscale", "Tailscale Tunnel", true)]
    [InlineData("ZeroTier One", "ZeroTier Virtual Port", true)]
    [InlineData("DockerNAT", "Hyper-V Virtual Ethernet Adapter", true)]
    [InlineData("Local Area Connection* 1", "Microsoft Wi-Fi Direct Virtual Adapter", false)]
    [InlineData("Bluetooth Network Connection", "Bluetooth Device (Personal Area Network)", true)]
    [InlineData("Ethernet", "TAP-Windows Adapter V9", true)]
    [InlineData("Oculus Virtual Audio", "Oculus Virtual Audio Device", true)]
    [InlineData("Virtual Desktop", "Virtual Desktop Audio", true)]
    [InlineData("Ethernet 3", "Npcap Loopback Adapter", true)]
    [InlineData("Ethernet 4", "OpenVPN Wintun", true)]
    public void IsExcludedName_FiltersVirtualAdapters(string name, string description, bool excluded)
    {
        Assert.Equal(excluded, NetworkAddresses.IsExcludedName(name, description));
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("169.254.86.244", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("224.0.0.1", true)]
    [InlineData("255.255.255.255", true)]
    [InlineData("192.168.1.35", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("100.121.114.96", false)]
    public void IsLinkLocalOrLoopback_ClassifiesAddresses(string ip, bool expected)
    {
        Assert.Equal(expected, NetworkAddresses.IsLinkLocalOrLoopback(IPAddress.Parse(ip)));
    }

    [Fact]
    public void SelectCandidates_FiltersVirtualAndSortsBestFirst()
    {
        var all = new[]
        {
            C("192.168.79.1", hasGateway: false, isVirtual: true, metric: 1),
            C("100.121.114.96", hasGateway: false, isVirtual: true, metric: 2),
            C("10.8.0.2", hasGateway: false, isVirtual: false, metric: 30),
            C("192.168.1.35", hasGateway: true, isVirtual: false, metric: 12),
            C("172.20.0.1", hasGateway: false, isVirtual: false, metric: 5),
        };

        var result = NetworkAddresses.SelectCandidates(all);

        Assert.Equal(new[] { "192.168.1.35", "172.20.0.1", "10.8.0.2" }, result.Select(c => c.Address).ToArray());
        Assert.All(result, c => Assert.False(c.IsVirtual));
    }

    [Fact]
    public void SelectCandidates_NoGateway_PrefersPrivate()
    {
        var all = new[]
        {
            C("100.121.114.96", hasGateway: false, isVirtual: false, metric: 1),
            C("192.168.0.10", hasGateway: false, isVirtual: false, metric: 20),
            C("10.1.1.1", hasGateway: false, isVirtual: false, metric: 15),
        };

        var result = NetworkAddresses.SelectCandidates(all);

        Assert.Equal("192.168.0.10", result[0].Address);
        Assert.Equal("10.1.1.1", result[1].Address);
        Assert.Equal("100.121.114.96", result[2].Address);
    }

    [Fact]
    public void SelectCandidates_AllVirtual_FallsBackToAllAddresses()
    {
        var all = new[]
        {
            C("192.168.79.1", isVirtual: true, metric: 1, name: "VMware Network Adapter VMnet8"),
            C("100.121.114.96", isVirtual: true, metric: 2, name: "Tailscale"),
        };

        var result = NetworkAddresses.SelectCandidates(all);

        Assert.Equal(2, result.Count);
        Assert.Equal("192.168.79.1", result[0].Address);
        Assert.All(result, c => Assert.True(c.IsVirtual));
    }

    [Fact]
    public void SelectCandidates_DuplicateAddress_IsReturnedOnce()
    {
        var all = new[]
        {
            C("192.168.1.35", hasGateway: true, metric: 20),
            C("192.168.1.35", hasGateway: false, metric: 5),
        };

        var result = NetworkAddresses.SelectCandidates(all);

        Assert.Single(result);
        Assert.True(result[0].HasGateway);
    }

    [Fact]
    public void SelectCandidates_EmptyInput_ReturnsEmpty()
    {
        Assert.Empty(NetworkAddresses.SelectCandidates(Array.Empty<IpCandidate>()));
    }

    [Fact]
    public void PickBest_UsesPreferredWhenStillPresent_OtherwiseFirst()
    {
        var candidates = new[] { C("192.168.1.35", true), C("10.0.0.5") };

        Assert.Equal("10.0.0.5", NetworkAddresses.PickBest(candidates, "10.0.0.5"));
        Assert.Equal("192.168.1.35", NetworkAddresses.PickBest(candidates, "172.16.1.1"));
        Assert.Equal("192.168.1.35", NetworkAddresses.PickBest(candidates, null));
        Assert.Null(NetworkAddresses.PickBest(Array.Empty<IpCandidate>(), "192.168.1.35"));
    }

    [Fact]
    public void GetCandidates_OnCurrentMachine_ExcludesVirtualAndLinkLocal()
    {
        var candidates = NetworkAddresses.GetCandidates();
        foreach (var c in candidates)
        {
            Assert.False(c.Address.StartsWith("127.", StringComparison.Ordinal));
            Assert.False(c.Address.StartsWith("169.254.", StringComparison.Ordinal));
            Assert.DoesNotContain("Tailscale", c.InterfaceName, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("VMware", c.InterfaceName, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("vEthernet", c.InterfaceName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
