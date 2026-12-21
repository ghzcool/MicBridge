using MicBridge.Core;
using MicBridge.Core.Audio;
using MicBridge.Core.Localization;
using MicBridge.Core.Server;
using MicBridge.Core.Updates;
using MicBridge.Core.Video;

namespace MicBridge.UI;

/// <summary>Контекст приложения: иконка в трее, панель, управление сервером и аудиобэкендом.</summary>
public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly SettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly AutostartManager _autostart;
    private readonly VirtualCameraCoordinator _cameraCoordinator;
    private readonly IReadOnlyList<IpCandidate> _candidates;
    private readonly PopupPanel _panel;
    private readonly NotifyIcon _notifyIcon;
    private readonly MicServer _server;
    private readonly UpdateService _updateService;
    private readonly SemaphoreSlim _ops = new(1, 1);
    private readonly System.Windows.Forms.Timer _watchdog;
    private readonly RegisteredWaitHandle? _showRegistration;

    private Icon? _trayIcon;
    private IVirtualMicBackend? _backend;
    private string _selectedIp;
    private int _port;
    private bool _serverEnabled = true;
    private bool _exiting;
    private bool _recovering;
    private long _lastPanelHiddenTick;

    // Состояние для UI (изменяется только в UI-потоке)
    private ServerPhase _phase = ServerPhase.Stopped;
    private string? _phaseError;
    private ClientInfo? _client;
    private bool _micActive;
    private bool _pcAudioNegotiated;
    private bool _pcAudioRunning;
    private string? _pcAudioError;
    private bool _backendOk;
    private string? _backendName;
    private string? _backendCaptureName;
    private string? _backendError = Loc.T(L.BackendChecking);
    private TrayStatus _status = (TrayStatus)(-1);
    private UpdateUiState _updateState = UpdateStateMachine.Initial();
    private UpdatePlan? _availableUpdate;
    private bool _updateBusy;
    private VirtualCameraHostState? _cameraHostState;
    private VirtualCameraPanelState _cameraPanelState = VirtualCameraPanelState.Waiting;
    private bool _videoActive;
    private bool _videoPublisherAvailable = true;

    public TrayApplicationContext(bool showPanelInitially, EventWaitHandle? showEvent)
    {
        _settingsStore = new SettingsStore();
        _settings = _settingsStore.Load();
        _autostart = new AutostartManager();
        _cameraCoordinator = new VirtualCameraCoordinator();
        _port = AppSettings.IsValidPort(_settings.Port) ? _settings.Port : AppInfo.DefaultPort;
        _candidates = NetworkAddresses.GetCandidates();
        _selectedIp = NetworkAddresses.PickBest(_candidates, _settings.PreferredIp) ?? string.Empty;

        _server = new MicServer(() => Volatile.Read(ref _backend));
        _server.PhaseChanged += OnServerPhaseChanged;
        _server.ClientChanged += OnClientChanged;
        _server.MicActiveChanged += OnMicActiveChanged;
        _server.LevelChanged += OnLevelChanged;
        _server.PcAudioChanged += OnPcAudioChanged;
        _server.VideoActiveChanged += OnVideoActiveChanged;
        _server.VideoPublisherAvailableChanged += OnVideoPublisherAvailableChanged;
        _updateService = new UpdateService();

        _panel = new PopupPanel();
        _ = _panel.Handle; // создаём handle заранее, чтобы BeginInvoke работал с самого начала
        _panel.SetAddresses(_candidates, _selectedIp);
        _panel.SetConnection(_selectedIp, _port);
        _panel.ServerToggleChanged += OnServerToggleChanged;
        _panel.PcAudioToggleChanged += OnPcAudioToggleChanged;
        _panel.AutostartToggleChanged += OnAutostartToggleChanged;
        _panel.ConnectionApplyRequested += OnConnectionApplyRequested;
        _panel.CopyRequested += OnCopyRequested;
        _panel.ExitRequested += OnExitRequested;
        _panel.UpdateActionRequested += OnUpdateActionRequested;
        _panel.PanelHidden += () => _lastPanelHiddenTick = Environment.TickCount64;
        _panel.SetUpdateState(_updateState);
        _panel.SetVirtualCameraState(_cameraPanelState);
        _panel.SetAutostart(_settings.StartWithWindows);
        _cameraCoordinator.StateChanged += OnCameraStateChanged;

        _notifyIcon = new NotifyIcon
        {
            Visible = true,
            Text = "MicBridge",
        };
        _notifyIcon.MouseClick += OnTrayMouseClick;

        AppLog.Info($"Найдено адресов для подключения: {_candidates.Count}" +
                    (_candidates.Count > 0 ? " (" + string.Join(", ", _candidates.Select(c => c.Address)) + ")" : string.Empty));
        AppLog.Info($"IP для QR: {(_selectedIp.Length > 0 ? _selectedIp : "нет")}, порт: {_port}");

        UpdateVisualState();

        // Первичный запуск сервера и аудиобэкенда (синхронно, до начала цикла сообщений)
        _ = RunOperationAsync(RestartServerCoreAsync);

        _watchdog = new System.Windows.Forms.Timer { Interval = 2000 };
        _watchdog.Tick += OnWatchdogTick;
        _watchdog.Start();

        if (showEvent != null)
        {
            _showRegistration = ThreadPool.RegisterWaitForSingleObject(
                showEvent,
                (_, _) => PostToUi(ShowPanelFromTray),
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        if (showPanelInitially)
        {
            // Показываем панель после старта цикла сообщений, чтобы активация окна сработала корректно
            _panel.BeginInvoke(new Action(ShowPanelFromTray));
        }

        // Автопроверка обновлений в фоне после старта трея; ошибки сети не показываются.
        _panel.BeginInvoke(new Action(() => _ = CheckForUpdatesAsync(manual: false)));

        // Синхронизация автозапуска с настройкой в фоне (best-effort, ошибки реестра не ломают запуск).
        bool startWithWindows = _settings.StartWithWindows;
        _ = Task.Run(() => SyncAutostartSetting(startWithWindows));

        // Виртуальная камера создаётся не при старте приложения, а только после подключения телефона
        // (см. OnClientChanged / VirtualCameraCoordinator).
    }

    // ------------------------------------------------------------------ Потоки/события

    private void PostToUi(Action action)
    {
        if (_exiting || _panel.IsDisposed)
            return;
        try
        {
            if (_panel.IsHandleCreated && _panel.InvokeRequired)
                _panel.BeginInvoke(action);
            else
                action();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось передать действие в UI-поток: {ex.Message}");
        }
    }

    private TrayStatus CurrentStatus()
    {
        if (_client != null) return TrayStatus.Connected;
        if (_phase == ServerPhase.Error) return TrayStatus.Error;
        if (_phase == ServerPhase.Listening) return TrayStatus.Listening;
        return TrayStatus.Stopped;
    }

    private string BuildTooltip(TrayStatus status)
    {
        string text = status switch
        {
            TrayStatus.Connected => Loc.T(L.TooltipConnected, _client?.DisplayName ?? Loc.T(L.PhoneFallback)),
            TrayStatus.Listening => Loc.T(L.TooltipWaiting),
            TrayStatus.Error => Loc.T(L.TooltipError),
            _ => Loc.T(L.TooltipDisconnected),
        };
        if (text.Length > 63)
            text = text.Substring(0, 60) + "...";
        return text;
    }

    private void UpdateVisualState()
    {
        if (_exiting)
            return;

        var status = CurrentStatus();
        _panel.SetServerState(_serverEnabled, _phase, _phaseError);
        _panel.SetBackend(_backendOk, _backendName, _backendCaptureName, _backendError);
        _panel.SetClient(_client);
        _panel.SetPcAudio(_client != null && _pcAudioNegotiated, _client != null && _pcAudioRunning, _client != null ? _pcAudioError : null);
        _cameraPanelState = ComputeCameraPanelState();
        _panel.SetVirtualCameraState(_cameraPanelState);

        if (_status != status || _trayIcon == null)
        {
            _status = status;
            var old = _trayIcon;
            _trayIcon = TrayIconFactory.Create(status);
            _notifyIcon.Icon = _trayIcon;
            old?.Dispose();
        }
        _notifyIcon.Text = BuildTooltip(status);
    }

    private void ApplyPhase(ServerPhase phase, string? error)
    {
        _phase = phase;
        _phaseError = phase == ServerPhase.Stopped ? null : error;
        UpdateVisualState();
    }

    private void OnServerPhaseChanged(ServerPhase phase, string? error)
    {
        if (phase != ServerPhase.Listening)
            _cameraCoordinator.SetConnected(false);
        PostToUi(() =>
        {
            if (_exiting)
                return;
            ApplyPhase(phase, error);
        });
    }

    private void OnClientChanged(ClientInfo? info)
    {
        // Аудиосессия установлена (HELLO_ACK) — создаём/запускаем камеру в фоне; при отключении/обрыве — удаляем.
        _cameraCoordinator.SetConnected(info != null);
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _client = info;
            if (info == null)
            {
                _micActive = false;
                _pcAudioNegotiated = false;
                _pcAudioRunning = false;
                _pcAudioError = null;
                _videoActive = false;
                _panel.SetMicActive(false);
                _panel.SetLevel(0f);
            }
            UpdateVisualState();
        });
    }

    private void OnMicActiveChanged(bool active)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _micActive = active && _client != null;
            _panel.SetMicActive(_micActive);
            if (!_micActive)
                _panel.SetLevel(0f);
        });
    }

    private void OnLevelChanged(float level)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _panel.SetLevel(_client != null && _micActive ? level : 0f);
        });
    }

    private void OnPcAudioChanged(PcAudioState state)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            bool hasClient = _client != null;
            _pcAudioNegotiated = hasClient && state.Negotiated;
            _pcAudioRunning = hasClient && state.Running;
            _pcAudioError = hasClient ? state.Error : null;
            UpdateVisualState();
        });
    }

    private void OnPcAudioToggleChanged(bool enabled)
    {
        if (_exiting)
            return;
        AppLog.Info(enabled ? "Панель: запрос включить звук на телефон" : "Панель: запрос выключить звук на телефон");
        _ = SetPcAudioFromPanelAsync(enabled);
    }

    private async Task SetPcAudioFromPanelAsync(bool enabled)
    {
        try
        {
            await _server.RequestPcAudioAsync(enabled);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось переключить звук на телефон из панели: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ Управление сервером

    private async Task RunOperationAsync(Func<Task> operation)
    {
        try
        {
            await _ops.WaitAsync();
            try
            {
                await operation();
            }
            finally
            {
                _ops.Release();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"Ошибка операции управления сервером: {ex.GetType().Name}: {ex.Message}");
            PostToUi(() =>
            {
                if (!_exiting)
                    ApplyPhase(ServerPhase.Error, Loc.T(L.PhaseInternalError));
            });
        }
    }

    private void OpenBackendUi()
    {
        DisposeBackend();
        // Защита от цифрового эха: при старте сервера/открытии бэкенда возвращаем физический вывод по умолчанию,
        // если Windows назначила им виртуальный микрофон (например, Speakers (Unitra Virtual Audio Cable)).
        DefaultPlaybackGuard.EnsurePhysicalDefault("запуск сервера");
        try
        {
            var backend = VirtualMicBackend.Open();
            Volatile.Write(ref _backend, backend);
            _backendOk = true;
            _backendName = backend.DisplayName;
            _backendCaptureName = backend.CaptureDeviceName;
            _backendError = null;
        }
        catch (VirtualMicUnavailableException ex)
        {
            _backendOk = false;
            _backendName = null;
            _backendCaptureName = null;
            _backendError = ex.Message;
            AppLog.Error($"Виртуальный микрофон недоступен: {ex.Message}");
        }
        catch (Exception ex)
        {
            _backendOk = false;
            _backendName = null;
            _backendCaptureName = null;
            _backendError = Loc.T(L.MicNotFound);
            AppLog.Error($"Ошибка инициализации аудиобэкенда: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void DisposeBackend()
    {
        var backend = Interlocked.Exchange(ref _backend, null);
        if (backend == null)
            return;
        try { backend.Dispose(); }
        catch (Exception ex) { AppLog.Warn($"Ошибка освобождения аудиобэкенда: {ex.Message}"); }
    }

    /// <summary>Полный цикл: остановить сервер, освободить бэкенд, при необходимости открыть заново и запустить.</summary>
    private async Task RestartServerCoreAsync()
    {
        _cameraCoordinator.SetConnected(false);
        await _server.StopAsync();
        DisposeBackend();
        ApplyPhase(ServerPhase.Stopped, null);

        if (!_serverEnabled || _exiting)
        {
            UpdateVisualState();
            return;
        }

        OpenBackendUi();
        UpdateVisualState();

        if (!_backendOk)
        {
            ApplyPhase(ServerPhase.Error, Loc.T(L.PhaseVirtualMicUnavailable));
            return;
        }

        _videoActive = false;
        _videoPublisherAvailable = true;
        try
        {
            _server.Start(_port);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Не удалось запустить сервер: {ex.Message}");
            ApplyPhase(ServerPhase.Error, Loc.T(L.PhaseInternalError));
        }
    }

    private void OnServerToggleChanged(bool enabled)
    {
        if (_exiting)
            return;
        _serverEnabled = enabled;
        AppLog.Info(enabled ? "Пользователь включил сервер" : "Пользователь выключил сервер");
        UpdateVisualState();
        _ = RunOperationAsync(RestartServerCoreAsync);
    }

    private void OnWatchdogTick(object? sender, EventArgs e)
    {
        if (_exiting || _recovering || !_serverEnabled)
            return;
        var backend = Volatile.Read(ref _backend);
        if (backend == null || !_backendOk || !_server.IsListening)
            return;
        if (backend.IsHealthy)
            return;

        AppLog.Warn("Аудиовыход WASAPI остановился — переинициализация бэкенда");
        _recovering = true;
        _ = RunOperationAsync(async () =>
        {
            try
            {
                await RecoverBackendCoreAsync();
            }
            finally
            {
                _recovering = false;
            }
        });
    }

    private async Task RecoverBackendCoreAsync()
    {
        DisposeBackend();
        _backendOk = false;
        _backendError = Loc.T(L.BackendReinitializing);
        UpdateVisualState();

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            await Task.Delay(2000);
            if (!_serverEnabled || _exiting)
                return;
            OpenBackendUi();
            if (_backendOk)
            {
                AppLog.Info($"Аудиобэкенд восстановлен с попытки {attempt}");
                UpdateVisualState();
                return;
            }
            AppLog.Warn($"Попытка восстановления аудиобэкенда {attempt} из 3 не удалась");
        }

        if (_exiting)
            return;
        await _server.StopAsync();
        ApplyPhase(ServerPhase.Error, Loc.T(L.PhaseBackendUnavailable));
    }

    // ------------------------------------------------------------------ Виртуальная камера

    private void OnCameraStateChanged(VirtualCameraHostState? state)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _cameraHostState = state;
            UpdateVisualState();
        });
    }

    private VirtualCameraPanelState ComputeCameraPanelState() =>
        VirtualCameraUiStateResolver.Resolve(_cameraHostState, _client != null, _videoPublisherAvailable, _videoActive);

    private void OnVideoActiveChanged(bool active)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _videoActive = active;
            UpdateVisualState();
        });
    }

    private void OnVideoPublisherAvailableChanged(bool available)
    {
        PostToUi(() =>
        {
            if (_exiting)
                return;
            _videoPublisherAvailable = available;
            UpdateVisualState();
        });
    }

    // ------------------------------------------------------------------ Автозапуск с Windows

    private void SyncAutostartSetting(bool enabled)
    {
        try
        {
            if (!_autostart.Apply(enabled))
                AppLog.Warn("Автозапуск: не удалось синхронизировать значение реестра при старте");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Автозапуск: ошибка синхронизации при старте: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void OnAutostartToggleChanged(bool enabled)
    {
        if (_exiting)
            return;
        bool previous = _settings.StartWithWindows;
        if (previous == enabled)
            return;

        bool ok = false;
        string? failure = null;
        try
        {
            if (!_autostart.Apply(enabled))
            {
                failure = "не удалось изменить значение реестра";
            }
            else
            {
                _settings.StartWithWindows = enabled;
                if (!_settingsStore.Save(_settings))
                {
                    failure = "не удалось сохранить settings.json";
                    _settings.StartWithWindows = previous;
                    // откатываем реестр к предыдущему состоянию
                    _autostart.Apply(previous);
                }
                else
                {
                    ok = true;
                }
            }
        }
        catch (Exception ex)
        {
            failure = $"{ex.GetType().Name}: {ex.Message}";
            _settings.StartWithWindows = previous;
            try { _autostart.Apply(previous); } catch { }
        }

        if (!ok)
        {
            _settings.StartWithWindows = previous;
            _panel.SetAutostart(previous);
            AppLog.Warn($"Автозапуск: не удалось {(enabled ? "включить" : "выключить")} ({failure})");
            return;
        }

        _panel.SetAutostart(enabled);
        AppLog.Info(enabled ? "Автозапуск с Windows включён" : "Автозапуск с Windows выключен");
    }

    // ------------------------------------------------------------------ Обновления

    private void OnUpdateActionRequested()
    {
        if (_exiting || _updateBusy)
            return;
        if (_updateState.Phase == UpdateUiPhase.Available && _availableUpdate != null)
        {
            _ = InstallUpdateAsync(_availableUpdate);
            return;
        }
        if (UpdatePresentation.OffersReleasePage(_updateState) && !string.IsNullOrWhiteSpace(_updateState.ReleaseUrl))
        {
            OpenReleasePage(_updateState.ReleaseUrl!);
            return;
        }
        _ = CheckForUpdatesAsync(manual: true);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_exiting || _updateBusy)
            return;
        _updateBusy = true;
        _availableUpdate = null;
        _updateState = UpdateStateMachine.BeginCheck();
        _panel.SetUpdateState(_updateState);
        try
        {
            var result = await _updateService.CheckAsync();
            if (_exiting)
                return;
            if (result.Kind == UpdateCheckKind.Available)
                _availableUpdate = result.Plan;
            _updateState = UpdateStateMachine.ApplyCheckResult(result, manual);
            _panel.SetUpdateState(_updateState);
            if (result.Kind == UpdateCheckKind.Error)
                AppLog.Warn($"Проверка обновлений: {result.ErrorKind} ({result.Detail})");
            else if (result.Kind == UpdateCheckKind.Available)
                AppLog.Info($"Доступно обновление v{result.Plan?.VersionText}");
            else
                AppLog.Info($"Обновления: установлена последняя версия (v{AppInfo.Version})");
        }
        catch (Exception ex)
        {
            if (!_exiting)
            {
                AppLog.Warn($"Ошибка проверки обновлений: {ex.GetType().Name}: {ex.Message}");
                _updateState = UpdateStateMachine.ApplyCheckResult(
                    new UpdateCheckResult(UpdateCheckKind.Error, null, ErrorKind: UpdateErrorKind.Network, Detail: ex.Message),
                    manual);
                _panel.SetUpdateState(_updateState);
            }
        }
        finally
        {
            _updateBusy = false;
        }
    }

    private async Task InstallUpdateAsync(UpdatePlan plan)
    {
        if (_exiting || _updateBusy)
            return;
        _updateBusy = true;
        string version = plan.VersionText;
        _updateState = UpdateStateMachine.BeginDownload(plan);
        _panel.SetUpdateState(_updateState);
        AppLog.Info($"Начата загрузка обновления v{version}");
        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (_exiting || _updateState.Phase != UpdateUiPhase.Downloading)
                    return;
                _updateState = UpdateStateMachine.WithDownloadProgress(_updateState, percent);
                _panel.SetUpdateState(_updateState);
            });
            var download = await _updateService.DownloadAsync(plan, progress);
            if (_exiting)
                return;

            string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            string logPath = Path.Combine(Path.GetDirectoryName(AppLog.DefaultLogPath) ?? Path.GetTempPath(), "update-error.log");
            string script = _updateService.PrepareAndLaunchInstaller(plan, download, exePath, Environment.ProcessId, logPath);
            AppLog.Info($"Обновление v{version} загружено и проверено; запущен помощник: {script}");
            _updateState = UpdateStateMachine.Restarting(version);
            _panel.SetUpdateState(_updateState);
            await Task.Delay(250);
            _updateBusy = false;
            await ExitAsync();
        }
        catch (UpdateException ex)
        {
            _updateBusy = false;
            if (_exiting)
                return;
            AppLog.Warn($"Ошибка установки обновления ({ex.Kind}): {ex.Message}");
            _updateState = UpdateStateMachine.Fail(ex.Kind, version, plan.ReleaseUrl);
            _panel.SetUpdateState(_updateState);
        }
        catch (Exception ex)
        {
            _updateBusy = false;
            if (_exiting)
                return;
            AppLog.Warn($"Ошибка установки обновления: {ex.GetType().Name}: {ex.Message}");
            _updateState = UpdateStateMachine.Fail(UpdateErrorKind.Install, version, plan.ReleaseUrl);
            _panel.SetUpdateState(_updateState);
        }
    }

    private void OpenReleasePage(string url)
    {
        if (!UpdateSecurity.IsAllowedHttpsUrl(url))
        {
            AppLog.Warn($"Ссылка на релиз отклонена: {url}");
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            AppLog.Info($"Открыта страница релиза: {url}");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось открыть страницу релиза: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------ Обработчики UI

    private void OnConnectionApplyRequested(string ip, int port)
    {
        if (_exiting)
            return;
        if (!AppSettings.IsValidPort(port))
            return;

        string newIp = _candidates.Any(c => c.Address == ip) ? ip : (ip.Length == 0 ? string.Empty : _selectedIp);
        if (newIp == _selectedIp && port == _port)
        {
            _panel.SetConnection(_selectedIp, _port); // нормализуем поле ввода
            return;
        }

        _selectedIp = newIp;
        _port = port;
        _settings.Port = port;
        _settings.PreferredIp = newIp.Length == 0 ? null : newIp;
        if (!_settingsStore.Save(_settings))
            AppLog.Warn("Не удалось сохранить настройки в settings.json");
        AppLog.Info($"Параметры подключения изменены: {(_selectedIp.Length > 0 ? _selectedIp : "нет IP")}:{_port}");
        _panel.SetConnection(_selectedIp, _port);
        UpdateVisualState();
        _ = RunOperationAsync(RestartServerCoreAsync);
    }

    private void OnCopyRequested(string text)
    {
        try
        {
            Clipboard.SetText(text);
            _panel.ShowCopiedFeedback();
            AppLog.Info($"Скопировано в буфер обмена: {text}");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось скопировать в буфер обмена: {ex.Message}");
        }
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (_exiting)
            return;
        if (_panel.Visible)
        {
            _panel.HidePanel();
            return;
        }
        long sinceHidden = Environment.TickCount64 - _lastPanelHiddenTick;
        if (_lastPanelHiddenTick != 0 && sinceHidden >= 0 && sinceHidden < 250)
            return; // этот же клик по иконке уже скрыл панель через деактивацию
        ShowPanelFromTray();
    }

    private void ShowPanelFromTray()
    {
        if (_exiting || _panel.IsDisposed)
            return;
        _panel.ShowPanel();
    }

    private void OnExitRequested()
    {
        _ = ExitAsync();
    }

    private async Task ExitAsync()
    {
        if (_exiting)
            return;
        _exiting = true;
        AppLog.Info("Выход по кнопке «Выход»");

        try { _watchdog.Stop(); } catch { }
        _showRegistration?.Unregister(null);
        try { _panel.HidePanel(); } catch { }

        try
        {
            await _ops.WaitAsync();
            try
            {
                await _server.StopAsync();
                DisposeBackend();
            }
            finally
            {
                _ops.Release();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"Ошибка при остановке сервера: {ex.Message}");
        }

        _cameraCoordinator.SetConnected(false);
        try
        {
            await _cameraCoordinator.DisposeAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"VirtualCameraCoordinator: ошибка остановки камеры при выходе: {ex.Message}");
        }
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch { }
        _trayIcon?.Dispose();
        _trayIcon = null;

        try
        {
            _panel.CloseForExit();
            _panel.Dispose();
        }
        catch { }

        AppLog.Info("MicBridge завершён");
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { _watchdog.Dispose(); } catch { }
            try { _notifyIcon.Dispose(); } catch { }
            try { _cameraCoordinator.Dispose(); } catch { }
            try { _updateService.Dispose(); } catch { }
            _trayIcon?.Dispose();
            _ops.Dispose();
        }
        base.Dispose(disposing);
    }
}
