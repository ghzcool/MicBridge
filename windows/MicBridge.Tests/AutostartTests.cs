using MicBridge.Core;

namespace MicBridge.Tests;

public class AutostartTests
{
    private const string ExePath = @"C:\Program Files\MicBridge\MicBridge.exe";
    private const string Quoted = "\"C:\\Program Files\\MicBridge\\MicBridge.exe\"";

    [Fact]
    public void Apply_Enable_WritesQuotedCommandToRunKey()
    {
        var store = new FakeRegistryStore();
        var manager = new AutostartManager(store, () => ExePath);

        Assert.False(manager.IsEnabled());
        Assert.Null(manager.GetCommand());
        Assert.True(manager.Apply(true));

        Assert.Equal(AutostartManager.RunKeyPath, store.LastKeyPath);
        Assert.Equal(AutostartManager.ValueName, store.LastValueName);
        Assert.Equal("Software\\Microsoft\\Windows\\CurrentVersion\\Run", AutostartManager.RunKeyPath);
        Assert.Equal("MicBridge", AutostartManager.ValueName);
        Assert.Equal(Quoted, store.GetValue(AutostartManager.RunKeyPath, AutostartManager.ValueName));
        Assert.Equal(Quoted, manager.GetCommand());
        Assert.True(manager.IsEnabled());
    }

    [Fact]
    public void Apply_Disable_DeletesValue()
    {
        var store = new FakeRegistryStore();
        var manager = new AutostartManager(store, () => ExePath);
        Assert.True(manager.Apply(true));
        Assert.True(manager.IsEnabled());

        Assert.True(manager.Apply(false));
        Assert.Null(manager.GetCommand());
        Assert.False(manager.IsEnabled());
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void Apply_DisableWhenMissing_IsIdempotent()
    {
        var store = new FakeRegistryStore();
        var manager = new AutostartManager(store, () => ExePath);
        Assert.True(manager.Apply(false));
        Assert.True(manager.Apply(false));
        Assert.Equal(2, store.DeleteCalls);
        Assert.False(manager.IsEnabled());
    }

    [Fact]
    public void Apply_EnableWithoutExecutablePath_FailsWithoutWriting()
    {
        var store = new FakeRegistryStore();
        var manager = new AutostartManager(store, () => null);
        Assert.False(manager.Apply(true));
        Assert.Equal(0, store.SetCalls);
        Assert.False(manager.IsEnabled());

        var manager2 = new AutostartManager(store, () => "   ");
        Assert.False(manager2.Apply(true));
        Assert.Equal(0, store.SetCalls);
    }

    [Fact]
    public void Apply_StoreReturnsFalse_PropagatesFailure()
    {
        var store = new FakeRegistryStore { SetResult = false, DeleteResult = false };
        var manager = new AutostartManager(store, () => ExePath);

        Assert.False(manager.Apply(true));
        Assert.False(manager.Apply(false));
        Assert.Equal(1, store.SetCalls);
        Assert.Equal(1, store.DeleteCalls);
    }

    [Fact]
    public void Apply_StoreThrows_ReturnsFalseWithoutException()
    {
        var store = new FakeRegistryStore { ThrowOnSet = true, ThrowOnDelete = true };
        var manager = new AutostartManager(store, () => ExePath);

        Assert.False(manager.Apply(true));
        Assert.False(manager.Apply(false));
    }

    [Fact]
    public void GetCommand_StoreThrows_ReturnsNullAndDisabled()
    {
        var store = new FakeRegistryStore { ThrowOnGet = true };
        var manager = new AutostartManager(store, () => ExePath);

        Assert.Null(manager.GetCommand());
        Assert.False(manager.IsEnabled());
    }

    [Fact]
    public void PathProviderThrows_ApplyReturnsFalseAndGetCommandNullOrCurrentCommandNull()
    {
        var store = new FakeRegistryStore();
        var manager = new AutostartManager(store, () => throw new InvalidOperationException("no path"));

        Assert.False(manager.Apply(true));
        Assert.Null(manager.CurrentCommand);
        Assert.Equal(0, store.SetCalls);
    }

    [Fact]
    public void BuildCommand_QuotesPathWithSpaces()
    {
        Assert.Equal("\"C:\\Micro Bridge\\MicBridge.exe\"", AutostartManager.BuildCommand("C:\\Micro Bridge\\MicBridge.exe"));
        Assert.Equal("\"C:\\Apps\\MicBridge.exe\"", AutostartManager.BuildCommand("C:\\Apps\\MicBridge.exe"));
    }

    [Fact]
    public void IsEnabled_RequiresNonEmptyCommand()
    {
        var store = new FakeRegistryStore();
        store.SetValue(AutostartManager.RunKeyPath, AutostartManager.ValueName, "");
        var manager = new AutostartManager(store, () => ExePath);
        Assert.False(manager.IsEnabled());
    }

    private sealed class FakeRegistryStore : IRegistryValueStore
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public bool SetResult { get; set; } = true;
        public bool DeleteResult { get; set; } = true;
        public bool ThrowOnSet { get; set; }
        public bool ThrowOnDelete { get; set; }
        public bool ThrowOnGet { get; set; }
        public int SetCalls { get; private set; }
        public int DeleteCalls { get; private set; }
        public string? LastKeyPath { get; private set; }
        public string? LastValueName { get; private set; }
        public int Count => _values.Count;

        public string? GetValue(string keyPath, string valueName)
        {
            if (ThrowOnGet)
                throw new InvalidOperationException("registry read failed");
            return _values.TryGetValue(keyPath + "\\" + valueName, out string? value) ? value : null;
        }

        public bool SetValue(string keyPath, string valueName, string value)
        {
            SetCalls++;
            LastKeyPath = keyPath;
            LastValueName = valueName;
            if (ThrowOnSet)
                throw new UnauthorizedAccessException("registry write denied");
            if (!SetResult)
                return false;
            _values[keyPath + "\\" + valueName] = value;
            return true;
        }

        public bool DeleteValue(string keyPath, string valueName)
        {
            DeleteCalls++;
            LastKeyPath = keyPath;
            LastValueName = valueName;
            if (ThrowOnDelete)
                throw new UnauthorizedAccessException("registry delete denied");
            if (!DeleteResult)
                return false;
            _values.Remove(keyPath + "\\" + valueName);
            return true;
        }
    }
}
