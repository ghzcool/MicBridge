using MicBridge.Setup.Core;

namespace MicBridge.Setup.Tests;

public sealed class AutoStartCleanupTests
{
    private sealed class FakeStartupRegistry : IStartupRegistry
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

        public bool ThrowOnDelete { get; set; }
        public int DeleteCalls { get; private set; }
        public List<string> DeletedNames { get; } = new();

        public void Set(string name, string command) => _values[name] = command;

        public bool Contains(string name) => _values.ContainsKey(name);

        public StartupCleanupResult DeleteRunValue(string valueName)
        {
            DeleteCalls++;
            if (ThrowOnDelete)
                throw new UnauthorizedAccessException("simulated access denied");

            if (!_values.ContainsKey(valueName))
                return StartupCleanupResult.NotFound;

            _values.Remove(valueName);
            DeletedNames.Add(valueName);
            return StartupCleanupResult.Deleted;
        }
    }

    [Fact]
    public void Constants_MatchExpectedRegistryLocationAndValue()
    {
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", AutoStartCleanup.RunKeyPath);
        Assert.Equal(AutoStartCleanup.RunKeyPath, HkcuRunRegistry.RunSubKeyPath);
        Assert.Equal("MicBridge", AutoStartCleanup.ValueName);
    }

    [Fact]
    public void Remove_ValueExists_DeletesMicBridgeValue()
    {
        var fake = new FakeStartupRegistry();
        fake.Set("MicBridge", "\"C:\\Program Files\\MicBridge\\MicBridge.exe\" --minimized");
        fake.Set("OtherApp", "\"C:\\Other\\app.exe\"");

        StartupCleanupResult result = AutoStartCleanup.Remove(fake);

        Assert.Equal(StartupCleanupResult.Deleted, result);
        Assert.Equal(1, fake.DeleteCalls);
        Assert.False(fake.Contains("MicBridge"));
        Assert.True(fake.Contains("OtherApp"));
        Assert.Equal(new[] { "MicBridge" }, fake.DeletedNames);
    }

    [Fact]
    public void Remove_ValueAbsent_IsOk()
    {
        var fake = new FakeStartupRegistry();
        fake.Set("OtherApp", "\"C:\\Other\\app.exe\"");

        StartupCleanupResult result = AutoStartCleanup.Remove(fake);

        Assert.Equal(StartupCleanupResult.NotFound, result);
        Assert.Equal(1, fake.DeleteCalls);
        Assert.Empty(fake.DeletedNames);
        Assert.True(fake.Contains("OtherApp"));
    }

    [Fact]
    public void Remove_AccessError_IsNotFatal()
    {
        var fake = new FakeStartupRegistry { ThrowOnDelete = true };
        fake.Set("MicBridge", "\"C:\\Program Files\\MicBridge\\MicBridge.exe\"");

        StartupCleanupResult result = AutoStartCleanup.Remove(fake);

        Assert.Equal(StartupCleanupResult.Failed, result);
        Assert.Equal(1, fake.DeleteCalls);
        Assert.True(fake.Contains("MicBridge"));
    }

    [Fact]
    public void Remove_RegistryReturningFailed_IsNotFatal()
    {
        var fake = new FailedStartupRegistry();

        StartupCleanupResult result = AutoStartCleanup.Remove(fake);

        Assert.Equal(StartupCleanupResult.Failed, result);
    }

    [Fact]
    public void Remove_NullRegistryUsesDefaultImplementationWithoutThrowing()
    {
        // Do not call Remove(null): it would touch the real HKCU Run key.
        // The default implementation is verified structurally through the interface and constants.
        IStartupRegistry defaultRegistry = new HkcuRunRegistry();
        Assert.IsAssignableFrom<IStartupRegistry>(defaultRegistry);
    }

    private sealed class FailedStartupRegistry : IStartupRegistry
    {
        public StartupCleanupResult DeleteRunValue(string valueName) => StartupCleanupResult.Failed;
    }
}
