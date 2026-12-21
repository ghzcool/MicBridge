namespace MicBridge.Core.Video;

/// <summary>
/// Потокобезопасный координатор жизненного цикла виртуальной камеры.
/// Камера создаётся только при подключённом телефоне (после установления аудиосессии) и удаляется при отключении,
/// остановке сервера и выходе. Все вызовы <see cref="VirtualCameraHost.Start(IVirtualCameraPlatform?)"/> и
/// <see cref="VirtualCameraHost.Dispose"/> выполняются последовательно в фоновом потоке; быстрые переключения
/// connect/disconnect/connect схлопываются до актуального желаемого состояния.
/// </summary>
public sealed class VirtualCameraCoordinator : IDisposable
{
    private readonly Func<VirtualCameraHost> _hostFactory;
    private readonly object _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _worker;
    private readonly TaskCompletionSource<bool> _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TaskCompletionSource<bool> _idleTcs = CreateCompletedIdle();
    private bool _idle = true;
    private bool _desiredConnected;
    private bool _disposed;
    private bool _failedCreate;
    private VirtualCameraHost? _host;
    private VirtualCameraHostState? _state;
    private int _eventDisposed;

    /// <summary>Текущее состояние созданного хоста камеры (null — камера не создана / удалена).</summary>
    public VirtualCameraHostState? State
    {
        get
        {
            lock (_gate)
                return _state;
        }
    }

    /// <summary>Уведомление об изменении состояния камеры; вызывается из фонового потока координатора.</summary>
    public event Action<VirtualCameraHostState?>? StateChanged;

    public VirtualCameraCoordinator(Func<VirtualCameraHost>? hostFactory = null)
    {
        _hostFactory = hostFactory ?? (() => VirtualCameraHost.Start());
        _worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "MicBridge.VirtualCamera",
        };
        _worker.Start();
    }

    /// <summary>Запросить создание/удаление камеры (не блокирует вызывающий поток и UI).</summary>
    public void SetConnected(bool connected)
    {
        lock (_gate)
        {
            if (_disposed || _desiredConnected == connected)
                return;
            _desiredConnected = connected;
            _failedCreate = false;
            MarkBusyLocked();
        }
        try { _wake.Set(); } catch (ObjectDisposedException) { }
    }

    /// <summary>Дождаться, пока фоновый поток обработает текущее запрошенное состояние.</summary>
    public Task WaitForIdleAsync()
    {
        lock (_gate)
            return _idleTcs.Task;
    }

    /// <summary>Остановить координатор и удалить камеру в фоне; задача завершается после Dispose хоста.</summary>
    public async Task DisposeAsync()
    {
        bool first;
        lock (_gate)
        {
            first = !_disposed;
            if (first)
            {
                _disposed = true;
                _desiredConnected = false;
                _failedCreate = false;
                MarkBusyLocked();
            }
        }
        if (first)
        {
            try { _wake.Set(); } catch (ObjectDisposedException) { }
        }

        await _stopped.Task.ConfigureAwait(false);
        if (Interlocked.Exchange(ref _eventDisposed, 1) == 0)
        {
            try { _wake.Dispose(); } catch { }
        }
    }

    public void Dispose()
    {
        try { DisposeAsync().GetAwaiter().GetResult(); } catch { }
    }

    private void WorkerLoop()
    {
        try
        {
            while (true)
            {
                VirtualCameraHost? hostToDispose = null;
                bool create = false;
                bool stop = false;
                bool publish = false;
                VirtualCameraHostState? newState = null;

                lock (_gate)
                {
                    if (_disposed)
                    {
                        if (_host != null)
                        {
                            hostToDispose = _host;
                            _host = null;
                        }
                        else
                        {
                            stop = true;
                            if (_state != null)
                            {
                                _state = null;
                                newState = null;
                                publish = true;
                            }
                            MarkIdleLocked();
                        }
                    }
                    else if (_desiredConnected)
                    {
                        if (_host == null && !_failedCreate)
                        {
                            create = true;
                        }
                        else
                        {
                            MarkIdleLocked();
                        }
                    }
                    else
                    {
                        if (_host != null)
                        {
                            hostToDispose = _host;
                            _host = null;
                        }
                        else
                        {
                            if (_state != null)
                            {
                                _state = null;
                                newState = null;
                                publish = true;
                            }
                            MarkIdleLocked();
                        }
                    }
                }

                if (create)
                {
                    VirtualCameraHost? host = null;
                    try
                    {
                        host = _hostFactory();
                    }
                    catch (Exception ex)
                    {
                        AppLog.Warn($"VirtualCameraCoordinator: ошибка запуска виртуальной камеры: {ex.GetType().Name}: {ex.Message}");
                    }

                    VirtualCameraHost? unwanted = null;
                    publish = false;
                    newState = null;
                    lock (_gate)
                    {
                        if (host == null)
                        {
                            _failedCreate = true;
                            if (_state != VirtualCameraHostState.NeedsSetup)
                            {
                                _state = VirtualCameraHostState.NeedsSetup;
                                newState = VirtualCameraHostState.NeedsSetup;
                                publish = true;
                            }
                        }
                        else if (_disposed || !_desiredConnected)
                        {
                            unwanted = host;
                            if (_state != null)
                            {
                                _state = null;
                                newState = null;
                                publish = true;
                            }
                        }
                        else
                        {
                            _host = host;
                            if (_state != host.State)
                            {
                                _state = host.State;
                                newState = host.State;
                                publish = true;
                            }
                        }
                    }

                    if (publish)
                        RaiseStateChanged(newState);
                    if (unwanted != null)
                        SafeDispose(unwanted);
                    continue;
                }

                if (hostToDispose != null)
                {
                    SafeDispose(hostToDispose);
                    newState = null;
                    lock (_gate)
                    {
                        publish = _state != null;
                        _state = null;
                    }
                    if (publish)
                        RaiseStateChanged(null);
                    continue;
                }

                if (publish)
                {
                    RaiseStateChanged(newState);
                    continue;
                }

                if (stop)
                    break;

                _wake.WaitOne();
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"VirtualCameraCoordinator: неожиданная ошибка фонового потока: {ex.GetType().Name}: {ex.Message}");
            VirtualCameraHost? leftover;
            lock (_gate)
            {
                leftover = _host;
                _host = null;
                _state = null;
                MarkIdleLocked();
            }
            if (leftover != null)
                SafeDispose(leftover);
        }
        finally
        {
            _stopped.TrySetResult(true);
        }
    }

    private static void SafeDispose(VirtualCameraHost host)
    {
        try { host.Dispose(); }
        catch (Exception ex) { AppLog.Warn($"VirtualCameraCoordinator: ошибка остановки виртуальной камеры: {ex.Message}"); }
    }

    private void RaiseStateChanged(VirtualCameraHostState? state)
    {
        var handler = StateChanged;
        if (handler == null)
            return;
        try { handler(state); }
        catch (Exception ex) { AppLog.Warn($"VirtualCameraCoordinator: обработчик StateChanged завершился ошибкой: {ex.Message}"); }
    }

    private void MarkBusyLocked()
    {
        if (_idle)
        {
            _idle = false;
            _idleTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    private void MarkIdleLocked()
    {
        if (!_idle)
        {
            _idle = true;
            _idleTcs.TrySetResult(true);
        }
    }

    private static TaskCompletionSource<bool> CreateCompletedIdle()
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult(true);
        return tcs;
    }
}
