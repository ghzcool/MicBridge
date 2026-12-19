using MicBridge.Core;

namespace MicBridge.Tests;

public class QrTests
{
    [Fact]
    public void Build_ProducesProtocolUri()
    {
        Assert.Equal("micbridge://connect?ip=192.168.1.35&port=47800&v=1", QrPayload.Build("192.168.1.35", 47800));
        Assert.Equal("micbridge://connect?ip=192.168.1.35&port=1024&v=1", QrPayload.Build(" 192.168.1.35 ", 1024));
        Assert.Equal("micbridge://connect?ip=my%20pc&port=65535&v=1", QrPayload.Build("my pc", 65535));
    }

    [Theory]
    [InlineData("", 47800)]
    [InlineData("   ", 47800)]
    [InlineData("192.168.1.35", 0)]
    [InlineData("192.168.1.35", -1)]
    [InlineData("192.168.1.35", 65536)]
    public void Build_InvalidArguments_Throw(string ip, int port)
    {
        Assert.ThrowsAny<ArgumentException>(() => QrPayload.Build(ip, port));
    }

    [Fact]
    public void TryParse_RoundTripsBuiltUri()
    {
        string uri = QrPayload.Build("192.168.1.35", 47800);
        Assert.True(QrPayload.TryParse(uri, out string ip, out int port, out string error));
        Assert.Equal("192.168.1.35", ip);
        Assert.Equal(47800, port);
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData("MICBRIDGE://connect?ip=10.0.0.5&port=50000&v=1", "10.0.0.5", 50000)]
    [InlineData("micbridge://connect?ip=10.0.0.5&port=50000", "10.0.0.5", 50000)]
    [InlineData("micbridge://connect?ip=10.0.0.5", "10.0.0.5", 47800)]
    [InlineData("micbridge://connect?port=50001&ip=host.local&v=1", "host.local", 50001)]
    [InlineData("  micbridge://connect?ip=192.168.1.35&port=47800&v=1  ", "192.168.1.35", 47800)]
    [InlineData("192.168.1.35:47800", "192.168.1.35", 47800)]
    [InlineData("my-pc.local:1024", "my-pc.local", 1024)]
    public void TryParse_ValidStrings_AreAccepted(string text, string expectedIp, int expectedPort)
    {
        Assert.True(QrPayload.TryParse(text, out string ip, out int port, out _));
        Assert.Equal(expectedIp, ip);
        Assert.Equal(expectedPort, port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("micbridge://connect?port=47800&v=1")]
    [InlineData("micbridge://connect?ip=&port=47800&v=1")]
    [InlineData("micbridge://connect?ip=192.168.1.35&port=0&v=1")]
    [InlineData("micbridge://connect?ip=192.168.1.35&port=65536&v=1")]
    [InlineData("micbridge://connect?ip=192.168.1.35&port=abc&v=1")]
    [InlineData("micbridge://connect?ip=10.0.0.5&port=50000&v=2")]
    [InlineData("micbridge://other?ip=192.168.1.35&port=47800&v=1")]
    [InlineData("http://connect?ip=192.168.1.35&port=47800&v=1")]
    [InlineData("192.168.1.35")]
    [InlineData("192.168.1.35:0")]
    [InlineData("192.168.1.35:70000")]
    [InlineData("192.168.1.35:abc")]
    [InlineData(":47800")]
    [InlineData("просто текст")]
    public void TryParse_InvalidStrings_AreRejected(string? text)
    {
        Assert.False(QrPayload.TryParse(text, out _, out _, out string error));
        Assert.NotEqual(string.Empty, error);
    }
}
