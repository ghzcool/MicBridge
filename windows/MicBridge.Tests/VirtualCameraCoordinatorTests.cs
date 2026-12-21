using System.Collections.Concurrent;
using System.Diagnostics;
using MicBridge.Core.Video;

namespace MicBridge.Tests;

public class VirtualCameraCoordinatorTests
{
    [Fact]
    public async Task BeforeConnect_CameraIsNotCreated()
    {
        int created = 0;
        using var coordinator = new VirtualCameraCoordinator(() =>
        {
            Interlocked.Increment(ref created);
            return VirtualCameraHost.Start(new FakePlatform());
        });

        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(60);

        Assert.Equal(0, created);
        Assert.Null(coordinator.State);

        coordinator.Dispose();
        Assert.Equal(0, created);
    }

    [Fact]
    public async Task Connect_CreatesAndStartsCameraInBackground()
    {
        int callerThread = Environment.CurrentManagedThreadId;
        int factoryThread = callerThread;
        FakePlatform? platform = null;
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            factoryThread = Environment.CurrentManagedThreadId;
            platform = new FakePlatform();
            return VirtualCameraHost.Start(platform);
        });
        var states = new ConcurrentQueue<VirtualCameraHostState?>();
        coordinator.StateChanged += states.Enqueue;

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.NotNull(platform);
        Assert.NotEqual(callerThread, factoryThread);
        Assert.Equal(1, platform!.InitializeCount);
        Assert.Equal(1, platform.CreateCount);
        Assert.Equal(1, platform.StartCount);
        Assert.Equal(VirtualCameraHostState.Available, coordinator.State);
        Assert.Contains(VirtualCameraHostState.Available, states);

        coordinator.Dispose();
    }

    [Fact]
    public async Task Disconnect_StopsRemovesReleasesAndShutsDownCamera()
    {
        FakePlatform? platform = null;
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            platform = new FakePlatform();
            return VirtualCameraHost.Start(platform);
        });
        var states = new ConcurrentQueue<VirtualCameraHostState?>();
        coordinator.StateChanged += states.Enqueue;

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(platform);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, platform!.StartCount);
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
        Assert.Null(coordinator.State);
        Assert.Equal(new VirtualCameraHostState?[] { VirtualCameraHostState.Available, null }, states.ToArray());

        coordinator.Dispose();
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
    }

    [Fact]
    public async Task Reconnect_CreatesNewHostAfterOldOneRemoved()
    {
        var platforms = new List<FakePlatform>();
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            var platform = new FakePlatform();
            lock (platforms)
                platforms.Add(platform);
            return VirtualCameraHost.Start(platform);
        });

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(platforms);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var first = platforms[0];
        Assert.Equal(1, first.StopCount);
        Assert.Equal(1, first.RemoveCount);
        Assert.Equal(1, first.ReleaseCount);
        Assert.Equal(1, first.ShutdownCount);

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, platforms.Count);
        var second = platforms[1];
        Assert.NotSame(first, second);
        Assert.Equal(1, second.StartCount);
        Assert.Equal(0, second.StopCount);
        Assert.Equal(1, first.StopCount);
        Assert.Equal(VirtualCameraHostState.Available, coordinator.State);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, second.StopCount);
        Assert.Equal(1, second.RemoveCount);
        Assert.Equal(1, second.ReleaseCount);
        Assert.Equal(1, second.ShutdownCount);
        coordinator.Dispose();
    }

    [Fact]
    public async Task FastConnectThenDisconnectDuringStart_DisposesCameraAfterStartReturns()
    {
        var platform = new FakePlatform { StartGate = new ManualResetEventSlim(false), StartEntered = new ManualResetEventSlim(false) };
        var coordinator = new VirtualCameraCoordinator(() => VirtualCameraHost.Start(platform));

        coordinator.SetConnected(true);
        await WaitUntilAsync(() => platform.StartEntered!.IsSet);
        coordinator.SetConnected(false);
        platform.StartGate.Set();

        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, platform.StartCount);
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
        Assert.Null(coordinator.State);
        coordinator.Dispose();
    }

    [Fact]
    public async Task FastConnectDisconnectConnectDuringStart_KeepsSingleStartedCamera()
    {
        var platform = new FakePlatform { StartGate = new ManualResetEventSlim(false), StartEntered = new ManualResetEventSlim(false) };
        var coordinator = new VirtualCameraCoordinator(() => VirtualCameraHost.Start(platform));

        coordinator.SetConnected(true);
        await WaitUntilAsync(() => platform.StartEntered!.IsSet);
        coordinator.SetConnected(false);
        coordinator.SetConnected(true);
        platform.StartGate.Set();

        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, platform.CreateCount);
        Assert.Equal(1, platform.StartCount);
        Assert.Equal(0, platform.StopCount);
        Assert.Equal(0, platform.RemoveCount);
        Assert.Equal(0, platform.ReleaseCount);
        Assert.Equal(0, platform.ShutdownCount);
        Assert.Equal(VirtualCameraHostState.Available, coordinator.State);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
        coordinator.Dispose();
    }

    [Fact]
    public async Task RapidToggles_FinalDisconnectDisposesEveryCreatedHostOnce()
    {
        var platforms = new List<FakePlatform>();
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            var platform = new FakePlatform();
            lock (platforms)
                platforms.Add(platform);
            return VirtualCameraHost.Start(platform);
        });

        for (int i = 0; i < 30; i++)
            coordinator.SetConnected(i % 2 == 0);
        coordinator.SetConnected(false);

        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Null(coordinator.State);
        lock (platforms)
        {
            foreach (var platform in platforms)
            {
                Assert.Equal(1, platform.ReleaseCount);
                Assert.Equal(1, platform.ShutdownCount);
                if (platform.StartCount > 0)
                {
                    Assert.Equal(1, platform.StartCount);
                    Assert.Equal(1, platform.StopCount);
                    Assert.Equal(1, platform.RemoveCount);
                }
            }
        }
        coordinator.Dispose();
    }

    [Fact]
    public async Task StartError_NeedsSetup_ReportsStatusAndAllowsReconnect()
    {
        int calls = 0;
        var platforms = new List<FakePlatform>();
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            calls++;
            var platform = calls == 1
                ? new FakePlatform { CreateHResult = VirtualCameraHost.REGDB_E_CLASSNOTREG }
                : new FakePlatform();
            lock (platforms)
                platforms.Add(platform);
            return VirtualCameraHost.Start(platform);
        });

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(VirtualCameraHostState.NeedsSetup, coordinator.State);
        Assert.Equal(1, calls);
        Assert.Equal(VirtualCameraPanelState.SetupRequired,
            VirtualCameraUiStateResolver.Resolve(coordinator.State, true, true, true));

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(coordinator.State);

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, calls);
        Assert.Equal(VirtualCameraHostState.Available, coordinator.State);
        lock (platforms)
        {
            Assert.Equal(0, platforms[0].StartCount);
            Assert.Equal(1, platforms[1].StartCount);
        }

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        lock (platforms)
        {
            Assert.Equal(1, platforms[1].StopCount);
            Assert.Equal(1, platforms[1].RemoveCount);
            Assert.Equal(1, platforms[1].ShutdownCount);
        }
        coordinator.Dispose();
    }

    [Fact]
    public async Task StartError_Unsupported_ReportsStatus()
    {
        var platform = new FakePlatform { StartHResult = VirtualCameraHost.E_NOTIMPL };
        using var coordinator = new VirtualCameraCoordinator(() => VirtualCameraHost.Start(platform));

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(VirtualCameraHostState.Unsupported, coordinator.State);
        Assert.Equal(VirtualCameraPanelState.Unsupported,
            VirtualCameraUiStateResolver.Resolve(coordinator.State, true, true, false));
        Assert.Equal(1, platform.StartCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
        Assert.Equal(0, platform.StopCount);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(coordinator.State);
        Assert.Equal(0, platform.StopCount);
    }

    [Fact]
    public async Task FactoryException_IsHandledAsNeedsSetup_AndRetriedOnlyAfterReconnect()
    {
        int calls = 0;
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            calls++;
            throw new InvalidOperationException("factory failure");
        });

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(VirtualCameraHostState.NeedsSetup, coordinator.State);
        Assert.Equal(1, calls);

        await Task.Delay(80);
        Assert.Equal(1, calls);

        coordinator.SetConnected(false);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(coordinator.State);

        coordinator.SetConnected(true);
        await coordinator.WaitForIdleAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, calls);

        coordinator.Dispose();
        Assert.Null(coordinator.State);
    }

    [Fact]
    public async Task DisposeDuringStart_RemovesCameraWhenStartCompletes()
    {
        var platform = new FakePlatform { StartGate = new ManualResetEventSlim(false), StartEntered = new ManualResetEventSlim(false) };
        var coordinator = new VirtualCameraCoordinator(() => VirtualCameraHost.Start(platform));

        coordinator.SetConnected(true);
        await WaitUntilAsync(() => platform.StartEntered!.IsSet);
        Task disposeTask = coordinator.DisposeAsync();
        Assert.False(disposeTask.IsCompleted);
        platform.StartGate.Set();

        await disposeTask.WaitAsync(TimeSpan.FromSeconds(5));
        await coordinator.DisposeAsync().WaitAsync(TimeSpan.FromSeconds(5));
        coordinator.Dispose();

        Assert.Equal(1, platform.CreateCount);
        Assert.Equal(1, platform.StartCount);
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
        Assert.Null(coordinator.State);
    }

    [Fact]
    public async Task DisposeWithoutConnect_DoesNotCreateOrThrow()
    {
        int created = 0;
        var coordinator = new VirtualCameraCoordinator(() =>
        {
            created++;
            return VirtualCameraHost.Start(new FakePlatform());
        });

        await coordinator.DisposeAsync().WaitAsync(TimeSpan.FromSeconds(5));
        coordinator.Dispose();
        coordinator.Dispose();

        Assert.Equal(0, created);
        Assert.Null(coordinator.State);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 3000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.ElapsedMilliseconds > timeoutMs)
                throw new TimeoutException("Условие не выполнилось вовремя");
            await Task.Delay(10);
        }
    }

    private sealed class FakePlatform : IVirtualCameraPlatform
    {
        private int _initializeCount;
        private int _shutdownCount;
        private int _createCount;
        private int _startCount;
        private int _stopCount;
        private int _removeCount;
        private int _releaseCount;

        public bool IsWindowsVersionSupported { get; set; } = true;
        public string VersionDescription { get; set; } = "10.0.22000";
        public int InitializeHResult { get; set; }
        public int CreateHResult { get; set; }
        public int StartHResult { get; set; }
        public ManualResetEventSlim? StartGate { get; set; }
        public ManualResetEventSlim? StartEntered { get; set; }
        public object Camera { get; } = new object();

        public int InitializeCount => Volatile.Read(ref _initializeCount);
        public int ShutdownCount => Volatile.Read(ref _shutdownCount);
        public int CreateCount => Volatile.Read(ref _createCount);
        public int StartCount => Volatile.Read(ref _startCount);
        public int StopCount => Volatile.Read(ref _stopCount);
        public int RemoveCount => Volatile.Read(ref _removeCount);
        public int ReleaseCount => Volatile.Read(ref _releaseCount);

        public int Initialize()
        {
            Interlocked.Increment(ref _initializeCount);
            return InitializeHResult;
        }

        public void Shutdown() => Interlocked.Increment(ref _shutdownCount);

        public int Create(string friendlyName, string sourceId, out object? camera)
        {
            Interlocked.Increment(ref _createCount);
            camera = CreateHResult == 0 ? Camera : null;
            return CreateHResult;
        }

        public int Start(object camera, IntPtr callback)
        {
            Interlocked.Increment(ref _startCount);
            StartEntered?.Set();
            StartGate?.Wait(5000);
            return StartHResult;
        }

        public int Stop(object camera)
        {
            Interlocked.Increment(ref _stopCount);
            return 0;
        }

        public int Remove(object camera)
        {
            Interlocked.Increment(ref _removeCount);
            return 0;
        }

        public void Release(object camera) => Interlocked.Increment(ref _releaseCount);
    }
}
