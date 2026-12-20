using System.Runtime.InteropServices;

namespace MicBridge.Core.Video;

public enum VirtualCameraHostState
{
    Available,
    NeedsSetup,
    Unsupported,
}

/// <summary>Платформенная обёртка над Media Foundation Virtual Camera API (подменяется в unit-тестах).</summary>
public interface IVirtualCameraPlatform
{
    bool IsWindowsVersionSupported { get; }
    string VersionDescription { get; }
    int Initialize();
    void Shutdown();
    int Create(string friendlyName, string sourceId, out object? camera);
    int Start(object camera, IntPtr callback);
    int Stop(object camera);
    int Remove(object camera);
    void Release(object camera);
}

/// <summary>
/// Host виртуальной камеры MicBridge: при старте приложения в фоне создаёт и запускает
/// Media Foundation Software Camera Source (MFCreateVirtualCamera + IMFVirtualCamera.Start),
/// при выходе останавливает/удаляет и освобождает. Ошибки COM/API/Privacy не роняют приложение.
/// </summary>
public sealed class VirtualCameraHost : IDisposable
{
    public const string FriendlyName = "MicBridge Virtual Camera";
    public const string SourceId = "{637020d5-4c0c-458f-a398-da7cfd406771}";
    public const int REGDB_E_CLASSNOTREG = unchecked((int)0x80040154);
    public const int CO_E_CLASSSTRING = unchecked((int)0x800401F3);
    public const int E_NOTIMPL = unchecked((int)0x80004001);
    public const int E_NOINTERFACE = unchecked((int)0x80004002);
    public const int E_ACCESSDENIED = unchecked((int)0x80070005);

    private readonly IVirtualCameraPlatform? _platform;
    private readonly object? _camera;
    private readonly bool _initialized;
    private int _disposed;

    public VirtualCameraHostState State { get; }
    public int HResult { get; }
    public string Detail { get; }
    public bool IsAvailable => State == VirtualCameraHostState.Available;

    private VirtualCameraHost(
        VirtualCameraHostState state,
        int hresult,
        string detail,
        IVirtualCameraPlatform? platform,
        object? camera,
        bool initialized)
    {
        State = state;
        HResult = hresult;
        Detail = detail;
        _platform = platform;
        _camera = camera;
        _initialized = initialized;
    }

    public static VirtualCameraHostState ClassifyHResult(int hr)
    {
        if (hr == E_NOTIMPL || hr == E_NOINTERFACE)
            return VirtualCameraHostState.Unsupported;
        return VirtualCameraHostState.NeedsSetup;
    }

    public static VirtualCameraHost Start(IVirtualCameraPlatform? platform = null)
    {
        platform ??= new WindowsVirtualCameraPlatform();
        string version = "unknown";
        try { version = platform.VersionDescription; } catch { }
        if (!platform.IsWindowsVersionSupported)
        {
            string detail = $"Windows build is not supported ({version}); MFCreateVirtualCamera requires Windows 11 build 22000+";
            AppLog.Warn($"VirtualCameraHost: {detail}");
            return new VirtualCameraHost(VirtualCameraHostState.Unsupported, E_NOTIMPL, detail, platform, null, false);
        }

        bool initialized = false;
        try
        {
            int initHr = platform.Initialize();
            if (initHr != 0)
            {
                string detail = $"MFStartup failed: 0x{initHr:X8}";
                AppLog.Warn($"VirtualCameraHost: {detail}");
                try { platform.Shutdown(); } catch { }
                return new VirtualCameraHost(ClassifyHResult(initHr), initHr, detail, platform, null, false);
            }
            initialized = true;

            int createHr = platform.Create(FriendlyName, SourceId, out object? camera);
            if (createHr != 0 || camera == null)
            {
                string detail = $"MFCreateVirtualCamera failed: 0x{createHr:X8}";
                AppLog.Warn($"VirtualCameraHost: {detail} ({DescribeHResult(createHr)})");
                try { if (camera != null) platform.Release(camera); } catch { }
                try { platform.Shutdown(); } catch { }
                return new VirtualCameraHost(ClassifyHResult(createHr), createHr, detail, platform, null, false);
            }

            int startHr = platform.Start(camera, IntPtr.Zero);
            if (startHr != 0)
            {
                string detail = $"IMFVirtualCamera.Start failed: 0x{startHr:X8}";
                AppLog.Warn($"VirtualCameraHost: {detail} ({DescribeHResult(startHr)})");
                try { platform.Release(camera); } catch { }
                try { platform.Shutdown(); } catch { }
                return new VirtualCameraHost(ClassifyHResult(startHr), startHr, detail, platform, null, false);
            }

            AppLog.Info($"VirtualCameraHost: виртуальная камера запущена («{FriendlyName}», sourceId {SourceId})");
            return new VirtualCameraHost(VirtualCameraHostState.Available, 0, "started", platform, camera, true);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            string detail = $"Media Foundation Virtual Camera API is unavailable: {ex.Message}";
            AppLog.Warn($"VirtualCameraHost: {detail}");
            if (initialized)
            {
                try { platform.Shutdown(); } catch { }
            }
            return new VirtualCameraHost(VirtualCameraHostState.Unsupported, E_NOTIMPL, detail, platform, null, false);
        }
        catch (Exception ex)
        {
            int hr = ex is COMException com ? com.ErrorCode : unchecked((int)0x80004005);
            string detail = $"Virtual camera start error: {ex.GetType().Name}: {ex.Message}";
            AppLog.Warn($"VirtualCameraHost: {detail}");
            if (initialized)
            {
                try { platform.Shutdown(); } catch { }
            }
            return new VirtualCameraHost(ClassifyHResult(hr), hr, detail, platform, null, false);
        }
    }

    private static string DescribeHResult(int hr)
    {
        if (hr == REGDB_E_CLASSNOTREG || hr == CO_E_CLASSSTRING)
            return "COM class not registered — run MicBridge.Setup.exe";
        if (hr == E_ACCESSDENIED)
            return "access denied / camera privacy";
        if (hr == E_NOTIMPL || hr == E_NOINTERFACE)
            return "API not supported";
        return "HRESULT error";
    }

    private void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                var platform = _platform;
                if (_camera != null && platform != null)
                {
                    try
                    {
                        int stopHr = platform.Stop(_camera);
                        if (stopHr != 0)
                            AppLog.Warn($"VirtualCameraHost: Stop вернул 0x{stopHr:X8}");
                    }
                    catch (Exception ex) { AppLog.Warn($"VirtualCameraHost: Stop error: {ex.Message}"); }
                    try
                    {
                        int removeHr = platform.Remove(_camera);
                        if (removeHr != 0)
                            AppLog.Warn($"VirtualCameraHost: Remove вернул 0x{removeHr:X8}");
                    }
                    catch (Exception ex) { AppLog.Warn($"VirtualCameraHost: Remove error: {ex.Message}"); }
                    try { platform.Release(_camera); } catch { }
                    AppLog.Info("VirtualCameraHost: виртуальная камера остановлена и удалена");
                }
                if (_initialized && platform != null)
                {
                    try { platform.Shutdown(); } catch { }
                }
            }
            catch { }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        Dispose(true);
    }
}

/// <summary>Реальная реализация через mfsensorgroup.dll (MFCreateVirtualCamera) и mfplat.dll (MFStartup).</summary>
public sealed class WindowsVirtualCameraPlatform : IVirtualCameraPlatform
{
    private const uint MF_VERSION = 0x00020070;
    private const uint MFSTARTUP_NOSOCKET = 0x1;
    private bool _mfStarted;

    public bool IsWindowsVersionSupported
    {
        get
        {
            try { return Environment.OSVersion.Version.Build >= 22000; }
            catch { return false; }
        }
    }

    public string VersionDescription
    {
        get
        {
            try { return Environment.OSVersion.Version.ToString(); }
            catch { return "unknown"; }
        }
    }

    public int Initialize()
    {
        if (_mfStarted)
            return 0;
        try
        {
            int hr = MFStartup(MF_VERSION, 0);
            if (hr == 0)
                _mfStarted = true;
            return hr;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new PlatformNotSupportedException("mfplat.dll MFStartup is unavailable", ex);
        }
    }

    public void Shutdown()
    {
        if (!_mfStarted)
            return;
        _mfStarted = false;
        try { MFShutdown(); } catch { }
    }

    public int Create(string friendlyName, string sourceId, out object? camera)
    {
        camera = null;
        try
        {
            int hr = NativeMFCreateVirtualCamera(
                0, // MFVirtualCameraType_SoftwareCameraSource
                0, // MFVirtualCameraLifetime_Session
                0, // MFVirtualCameraAccess_CurrentUser
                friendlyName,
                sourceId,
                IntPtr.Zero,
                0,
                out IMFVirtualCamera? nativeCamera);
            camera = nativeCamera;
            return hr;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new PlatformNotSupportedException("mfsensorgroup.dll MFCreateVirtualCamera is unavailable", ex);
        }
    }

    public int Start(object camera, IntPtr callback)
    {
        try { return ((IMFVirtualCamera)camera).Start(callback); }
        catch (COMException ex) { return ex.ErrorCode; }
    }

    public int Stop(object camera)
    {
        try { return ((IMFVirtualCamera)camera).Stop(); }
        catch (COMException ex) { return ex.ErrorCode; }
    }

    public int Remove(object camera)
    {
        try { return ((IMFVirtualCamera)camera).Remove(); }
        catch (COMException ex) { return ex.ErrorCode; }
    }

    public void Release(object camera)
    {
        try
        {
            if (Marshal.IsComObject(camera))
                Marshal.FinalReleaseComObject(camera);
        }
        catch { }
    }

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFStartup(uint version, uint flags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFShutdown();

    [DllImport("mfsensorgroup.dll", EntryPoint = "MFCreateVirtualCamera", ExactSpelling = true, CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int NativeMFCreateVirtualCamera(
        int type,
        int lifetime,
        int access,
        [MarshalAs(UnmanagedType.LPWStr)] string friendlyName,
        [MarshalAs(UnmanagedType.LPWStr)] string sourceId,
        IntPtr categories,
        uint categoryCount,
        [MarshalAs(UnmanagedType.Interface)] out IMFVirtualCamera? camera);

    // IMFVirtualCamera : IMFAttributes (30 методов IMFAttributes перед методами камеры); важен порядок слотов vtable.
    [ComImport, Guid("1C08A864-EF6C-4C75-AF59-5F2D68DA9563"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFVirtualCamera
    {
        [PreserveSig] int GetItem(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetItemType(IntPtr a, IntPtr b);
        [PreserveSig] int CompareItem(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int Compare(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int GetUINT32(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetUINT64(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetDouble(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetGUID(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetStringLength(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetString(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
        [PreserveSig] int GetAllocatedString(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int GetBlobSize(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetBlob(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
        [PreserveSig] int GetAllocatedBlob(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int GetUnknown(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetItem(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int DeleteItem(IntPtr a, IntPtr b);
        [PreserveSig] int DeleteAllItems(IntPtr a);
        [PreserveSig] int SetUINT32(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetUINT64(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetDouble(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetGUID(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetString(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int SetBlob(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
        [PreserveSig] int SetUnknown(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int LockStore(IntPtr a);
        [PreserveSig] int UnlockStore(IntPtr a);
        [PreserveSig] int GetCount(IntPtr a, IntPtr b);
        [PreserveSig] int GetItemByIndex(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
        [PreserveSig] int CopyAllItems(IntPtr a, IntPtr b);
        [PreserveSig] int AddDeviceSourceInfo(IntPtr a, IntPtr b);
        [PreserveSig] int AddProperty(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
        [PreserveSig] int AddRegistryEntry(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
        [PreserveSig] int Start(IntPtr pCallback);
        [PreserveSig] int Stop();
        [PreserveSig] int Remove();
    }
}
