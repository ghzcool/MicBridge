using MicBridge.Core.Video;

namespace MicBridge.Tests;

public class VirtualCameraHostTests
{
    [Fact]
    public void Start_Success_StartsCameraAndDisposeStopsRemovesReleasesAndShutsDown()
    {
        var platform = new FakePlatform();
        var host = VirtualCameraHost.Start(platform);

        Assert.Equal(VirtualCameraHostState.Available, host.State);
        Assert.True(host.IsAvailable);
        Assert.Equal(0, host.HResult);
        Assert.Equal(1, platform.InitializeCount);
        Assert.Equal(1, platform.CreateCount);
        Assert.Equal("MicBridge Virtual Camera", platform.LastFriendlyName);
        Assert.Equal("{637020d5-4c0c-458f-a398-da7cfd406771}", platform.LastSourceId);
        Assert.Equal(1, platform.StartCount);
        Assert.Same(platform.Camera, platform.LastCamera);

        host.Dispose();
        host.Dispose();
        Assert.Equal(1, platform.StopCount);
        Assert.Equal(1, platform.RemoveCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(1, platform.ShutdownCount);
    }

    [Fact]
    public void Start_NotRegisteredComClass_ReturnsNeedsSetupWithoutStart()
    {
        var platform = new FakePlatform { CreateHResult = VirtualCameraHost.REGDB_E_CLASSNOTREG };
        var host = VirtualCameraHost.Start(platform);

        Assert.Equal(VirtualCameraHostState.NeedsSetup, host.State);
        Assert.False(host.IsAvailable);
        Assert.Equal(VirtualCameraHost.REGDB_E_CLASSNOTREG, host.HResult);
        Assert.Contains("0x80040154", host.Detail);
        Assert.Equal(1, platform.InitializeCount);
        Assert.Equal(1, platform.CreateCount);
        Assert.Equal(0, platform.StartCount);
        Assert.Equal(0, platform.StopCount);
        Assert.Equal(0, platform.RemoveCount);
        Assert.Equal(1, platform.ShutdownCount);

        host.Dispose();
        Assert.Equal(0, platform.StopCount);
        Assert.Equal(0, platform.RemoveCount);
        Assert.Equal(1, platform.ShutdownCount);
    }

    [Fact]
    public void Start_StartFailure_ReleasesCameraAndReturnsNeedsSetup()
    {
        var platform = new FakePlatform { StartHResult = VirtualCameraHost.E_ACCESSDENIED };
        var host = VirtualCameraHost.Start(platform);

        Assert.Equal(VirtualCameraHostState.NeedsSetup, host.State);
        Assert.Equal(VirtualCameraHost.E_ACCESSDENIED, host.HResult);
        Assert.Equal(1, platform.CreateCount);
        Assert.Equal(1, platform.StartCount);
        Assert.Equal(1, platform.ReleaseCount);
        Assert.Equal(0, platform.StopCount);
        Assert.Equal(0, platform.RemoveCount);
        Assert.Equal(1, platform.ShutdownCount);
    }

    [Fact]
    public void Start_UnsupportedWindowsVersion_ReturnsUnsupportedWithoutCallingApi()
    {
        var platform = new FakePlatform { IsWindowsVersionSupported = false, VersionDescription = "10.0.19045" };
        var host = VirtualCameraHost.Start(platform);

        Assert.Equal(VirtualCameraHostState.Unsupported, host.State);
        Assert.Equal(0, platform.InitializeCount);
        Assert.Equal(0, platform.CreateCount);
        Assert.Equal(0, platform.StartCount);
        Assert.Contains("19045", host.Detail);
    }

    [Theory]
    [InlineData(VirtualCameraHost.E_NOTIMPL, VirtualCameraHostState.Unsupported)]
    [InlineData(VirtualCameraHost.E_NOINTERFACE, VirtualCameraHostState.Unsupported)]
    [InlineData(VirtualCameraHost.REGDB_E_CLASSNOTREG, VirtualCameraHostState.NeedsSetup)]
    [InlineData(VirtualCameraHost.CO_E_CLASSSTRING, VirtualCameraHostState.NeedsSetup)]
    [InlineData(VirtualCameraHost.E_ACCESSDENIED, VirtualCameraHostState.NeedsSetup)]
    [InlineData(unchecked((int)0x80004005), VirtualCameraHostState.NeedsSetup)]
    public void ClassifyHResult_MapsErrors(int hr, VirtualCameraHostState expected)
    {
        Assert.Equal(expected, VirtualCameraHost.ClassifyHResult(hr));
    }

    [Fact]
    public void UiStateResolver_MapsHostPublisherAndVideoActivity()
    {
        Assert.Equal(VirtualCameraPanelState.SetupRequired, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.NeedsSetup, true, true, true));
        Assert.Equal(VirtualCameraPanelState.Unsupported, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Unsupported, true, true, false));
        Assert.Equal(VirtualCameraPanelState.CameraUnavailable, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Available, true, false, true));
        Assert.Equal(VirtualCameraPanelState.Streaming, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Available, true, true, true));
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Available, true, true, false));
        Assert.Equal(VirtualCameraPanelState.Streaming, VirtualCameraUiStateResolver.Resolve(null, true, true, true));
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(null, true, true, false));
        Assert.Equal(VirtualCameraPanelState.CameraUnavailable, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Available, true, false, false));
        // Пока телефон не подключён, строка камеры всегда «Ожидание телефона», даже если хост успел вернуть ошибку.
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(null, false, true, false));
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.NeedsSetup, false, true, false));
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Unsupported, false, true, true));
        Assert.Equal(VirtualCameraPanelState.Waiting, VirtualCameraUiStateResolver.Resolve(VirtualCameraHostState.Available, false, false, true));
    }

    [Fact]
    public void Start_MissingApiOrMfStartupFailure_ReturnsUnsupported()
    {
        var platform = new FakePlatform { InitializeException = new DllNotFoundException("mfplat.dll") };
        var host = VirtualCameraHost.Start(platform);
        Assert.Equal(VirtualCameraHostState.Unsupported, host.State);
        Assert.Equal(0, platform.CreateCount);

        var platform2 = new FakePlatform { InitializeHResult = unchecked((int)0x8007007E) };
        var host2 = VirtualCameraHost.Start(platform2);
        Assert.Equal(VirtualCameraHostState.NeedsSetup, host2.State);
        Assert.Equal(0, platform2.CreateCount);
        Assert.Equal(1, platform2.ShutdownCount);

        var platform3 = new FakePlatform { CreateException = new PlatformNotSupportedException("MFCreateVirtualCamera missing") };
        var host3 = VirtualCameraHost.Start(platform3);
        Assert.Equal(VirtualCameraHostState.Unsupported, host3.State);
        Assert.Equal(0, platform3.StartCount);
        Assert.Equal(1, platform3.ShutdownCount);
    }

    private sealed class FakePlatform : IVirtualCameraPlatform
    {
        public bool IsWindowsVersionSupported { get; set; } = true;
        public string VersionDescription { get; set; } = "10.0.22000";
        public int InitializeHResult { get; set; }
        public int CreateHResult { get; set; }
        public int StartHResult { get; set; }
        public Exception? InitializeException { get; set; }
        public Exception? CreateException { get; set; }
        public object Camera { get; } = new object();
        public object? LastCamera { get; private set; }
        public string? LastFriendlyName { get; private set; }
        public string? LastSourceId { get; private set; }
        public int InitializeCount { get; private set; }
        public int ShutdownCount { get; private set; }
        public int CreateCount { get; private set; }
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }
        public int RemoveCount { get; private set; }
        public int ReleaseCount { get; private set; }

        public int Initialize()
        {
            InitializeCount++;
            if (InitializeException != null)
                throw InitializeException;
            return InitializeHResult;
        }

        public void Shutdown() => ShutdownCount++;

        public int Create(string friendlyName, string sourceId, out object? camera)
        {
            CreateCount++;
            LastFriendlyName = friendlyName;
            LastSourceId = sourceId;
            if (CreateException != null)
                throw CreateException;
            camera = CreateHResult == 0 ? Camera : null;
            return CreateHResult;
        }

        public int Start(object camera, IntPtr callback)
        {
            StartCount++;
            LastCamera = camera;
            return StartHResult;
        }

        public int Stop(object camera)
        {
            StopCount++;
            return 0;
        }

        public int Remove(object camera)
        {
            RemoveCount++;
            return 0;
        }

        public void Release(object camera) => ReleaseCount++;
    }
}
