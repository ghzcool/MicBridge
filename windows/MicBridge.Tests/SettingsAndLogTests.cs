using MicBridge.Core;

namespace MicBridge.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _dir;

    public SettingsTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "micbridge-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var store = new SettingsStore(_dir);
        var settings = store.Load();

        Assert.Equal(47800, settings.Port);
        Assert.Null(settings.PreferredIp);
        Assert.False(settings.StartWithWindows);
        Assert.EndsWith("settings.json", store.FilePath);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var store = new SettingsStore(_dir);
        Assert.True(store.Save(new AppSettings { Port = 50001, PreferredIp = "192.168.1.35" }));
        Assert.True(File.Exists(store.FilePath));

        string json = File.ReadAllText(store.FilePath);
        Assert.Contains("\"port\": 50001", json);
        Assert.Contains("\"preferredIp\": \"192.168.1.35\"", json);
        Assert.Contains("\"startWithWindows\": false", json);

        var loaded = store.Load();
        Assert.Equal(50001, loaded.Port);
        Assert.Equal("192.168.1.35", loaded.PreferredIp);
        Assert.False(loaded.StartWithWindows);
    }

    [Fact]
    public void StartWithWindows_RoundTripsTrueAndFalse()
    {
        var store = new SettingsStore(_dir);
        Assert.True(store.Save(new AppSettings { StartWithWindows = true }));
        Assert.Contains("\"startWithWindows\": true", File.ReadAllText(store.FilePath));
        Assert.True(store.Load().StartWithWindows);

        Assert.True(store.Save(new AppSettings { StartWithWindows = false }));
        Assert.Contains("\"startWithWindows\": false", File.ReadAllText(store.FilePath));
        Assert.False(store.Load().StartWithWindows);
    }

    [Theory]
    [InlineData("{\"startWithWindows\":true}", true)]
    [InlineData("{\"startWithWindows\":false}", false)]
    [InlineData("{\"StartWithWindows\":true}", true)]
    [InlineData("{\"startWithWindows\":\"true\"}", false)]
    [InlineData("{\"startWithWindows\":1}", false)]
    [InlineData("{\"startWithWindows\":null}", false)]
    [InlineData("{\"port\":47800}", false)]
    public void Load_ParsesStartWithWindowsStrictly(string json, bool expected)
    {
        var store = new SettingsStore(_dir);
        File.WriteAllText(store.FilePath, json);
        Assert.Equal(expected, store.Load().StartWithWindows);
    }

    [Theory]
    [InlineData("{ не json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("")]
    public void Load_CorruptFile_ReturnsDefaults(string content)
    {
        var store = new SettingsStore(_dir);
        File.WriteAllText(store.FilePath, content);

        var settings = store.Load();
        Assert.Equal(47800, settings.Port);
        Assert.Null(settings.PreferredIp);
    }

    [Theory]
    [InlineData("{\"port\":80,\"preferredIp\":\"192.168.1.35\"}", 47800, "192.168.1.35")]
    [InlineData("{\"port\":70000,\"preferredIp\":\"192.168.1.35\"}", 47800, "192.168.1.35")]
    [InlineData("{\"port\":\"abc\",\"preferredIp\":\"192.168.1.35\"}", 47800, "192.168.1.35")]
    [InlineData("{\"port\":1024,\"preferredIp\":\"not-an-ip\"}", 1024, null)]
    [InlineData("{\"port\":65535,\"preferredIp\":\"10.0.0.7\"}", 65535, "10.0.0.7")]
    [InlineData("{\"Port\":50000,\"PreferredIP\":\"192.168.1.35\"}", 50000, "192.168.1.35")]
    public void Load_ValidatesFields(string json, int expectedPort, string? expectedIp)
    {
        var store = new SettingsStore(_dir);
        File.WriteAllText(store.FilePath, json);

        var settings = store.Load();
        Assert.Equal(expectedPort, settings.Port);
        Assert.Equal(expectedIp, settings.PreferredIp);
    }

    [Theory]
    [InlineData(1023, false)]
    [InlineData(1024, true)]
    [InlineData(47800, true)]
    [InlineData(65535, true)]
    [InlineData(65536, false)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void IsValidPort_ChecksRange(int port, bool valid)
    {
        Assert.Equal(valid, AppSettings.IsValidPort(port));
    }
}

public class AppLogTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public AppLogTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "micbridge-logtests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "logs", "micbridge.log");
    }

    public void Dispose()
    {
        AppLog.Initialize(Path.Combine(_dir, "empty.log"));
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Write_CreatesLogWithLevelsAndMessages()
    {
        AppLog.Initialize(_path, 1024 * 1024);
        AppLog.Info("тест запуск");
        AppLog.Warn("тест предупреждение");
        AppLog.Error("тест ошибка\nвторая строка");

        string text = File.ReadAllText(_path);
        Assert.Contains("[INFO] тест запуск", text);
        Assert.Contains("[WARN] тест предупреждение", text);
        Assert.Contains("[ERROR] тест ошибка | вторая строка", text);
    }

    [Fact]
    public void Write_RotatesFileWhenExceededMaxSize()
    {
        AppLog.Initialize(_path, 400);
        for (int i = 0; i < 30; i++)
            AppLog.Info($"строка журнала номер {i:D2} с некоторым текстом для превышения лимита");

        Assert.True(File.Exists(_path));
        Assert.True(File.Exists(_path + ".old"));
        Assert.True(new FileInfo(_path).Length <= 500);
        Assert.Contains("номер 29", File.ReadAllText(_path));
    }
}
