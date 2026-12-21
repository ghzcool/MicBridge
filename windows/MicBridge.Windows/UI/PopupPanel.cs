using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using MicBridge.Core;
using MicBridge.Core.Audio;
using MicBridge.Core.Localization;
using MicBridge.Core.Server;
using MicBridge.Core.Updates;
using MicBridge.Core.Video;

namespace MicBridge.UI;

/// <summary>Всплывающая панель MicBridge у области уведомлений (без рамки, TopMost, тёмная тема).</summary>
public sealed class PopupPanel : Form
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private static readonly TextFormatFlags LeftCenter = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
    private static readonly TextFormatFlags RightCenter = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
    private static readonly TextFormatFlags CenterFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    private static readonly TextFormatFlags WrapFlags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    public event Action<bool>? ServerToggleChanged;
    public event Action<bool>? PcAudioToggleChanged;
    public event Action<bool>? AutostartToggleChanged;
    public event Action<string, int>? ConnectionApplyRequested;
    public event Action<string>? CopyRequested;
    public event Action? ExitRequested;
    public event Action? UpdateActionRequested;
    public event Action? PanelShown;
    public event Action? PanelHidden;

    private readonly Font _titleFont;
    private readonly Font _sectionFont;
    private readonly Font _valueFont;
    private readonly Font _bodyFont;
    private readonly Font _smallFont;
    private readonly Font _labelFont;
    private readonly Font _addressFont;
    private readonly Font _portFont;

    private readonly ToggleSwitch _serverToggle;
    private readonly ToggleSwitch _speakerToggle;
    private readonly ToggleSwitch _autostartToggle;
    private readonly IpSelector _ipSelector;
    private readonly TextBox _portBox;
    private readonly PillButton _copyButton;
    private readonly PillButton _updateButton;
    private readonly PillButton _exitButton;
    private readonly System.Windows.Forms.Timer _copyTimer;

    // Состояние
    private bool _serverEnabled = true;
    private ServerPhase _phase = ServerPhase.Stopped;
    private string? _phaseError;
    private ClientInfo? _client;
    private bool _micActive;
    private bool _pcAudioNegotiated;
    private bool _pcAudioRunning;
    private string? _pcAudioError;
    private float _level;
    private bool _backendOk;
    private string? _backendDisplay;
    private string? _backendCapture;
    private string? _backendError;
    private IReadOnlyList<IpCandidate> _candidates = Array.Empty<IpCandidate>();
    private string _selectedIp = string.Empty;
    private int _port = AppInfo.DefaultPort;
    private string? _portError;
    private string _ipPortText = string.Empty;
    private UpdateUiState _updateState = UpdateStateMachine.Initial();
    private VirtualCameraPanelState _cameraState = VirtualCameraPanelState.Waiting;
    private Bitmap? _qrBitmap;
    private bool _updatingUi;
    private bool _copyFeedbackShowing;
    private bool _allowClose;
    private PanelLayout? _layout;

    public TrayStatus Status =>
        _client != null ? TrayStatus.Connected :
        _phase == ServerPhase.Error ? TrayStatus.Error :
        _phase == ServerPhase.Listening ? TrayStatus.Listening : TrayStatus.Stopped;

    public string SelectedIp => _selectedIp;
    public int Port => _port;

    public PopupPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Text = "MicBridge";
        BackColor = Theme.Background;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;

        _titleFont = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
        _sectionFont = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        _valueFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        _bodyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        _smallFont = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        _labelFont = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
        _addressFont = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Point);
        _portFont = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);

        _serverToggle = new ToggleSwitch { AccessibleName = Loc.T(L.A11yServerToggle) };
        _serverToggle.CheckedChanged += (_, _) => ServerToggleChanged?.Invoke(_serverToggle.Checked);

        _speakerToggle = new ToggleSwitch { AccessibleName = Loc.T(L.A11yPcAudioToggle), AllowToggle = false };
        _speakerToggle.CheckedChanged += (_, _) => PcAudioToggleChanged?.Invoke(_speakerToggle.Checked);

        _autostartToggle = new ToggleSwitch { AccessibleName = Loc.T(L.AutostartTitle) };
        _autostartToggle.CheckedChanged += (_, _) => AutostartToggleChanged?.Invoke(_autostartToggle.Checked);

        _ipSelector = new IpSelector { Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point), AccessibleName = Loc.T(L.A11yIpSelector) };
        _ipSelector.SelectedItemChanged += _ => TryApplyFromInputs();

        _portBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.InputBackground,
            ForeColor = Theme.TextPrimary,
            Font = _portFont,
            TextAlign = HorizontalAlignment.Center,
            MaxLength = 5,
            Text = AppInfo.DefaultPort.ToString(CultureInfo.InvariantCulture),
            TabIndex = 0,
            AccessibleName = Loc.T(L.A11yPort),
        };
        _portBox.KeyPress += OnPortKeyPress;
        _portBox.TextChanged += OnPortTextChanged;
        _portBox.KeyDown += OnPortKeyDown;
        _portBox.LostFocus += OnPortLostFocus;
        _portBox.Enter += (_, _) => Invalidate();
        _portBox.Leave += (_, _) => Invalidate();

        _copyButton = new PillButton { Text = Loc.T(L.ButtonCopy), SurfaceColor = Theme.Card, Font = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point), AccessibleName = Loc.T(L.A11yCopy) };
        _copyButton.Click += (_, _) =>
        {
            CommitPortIfEdited();
            if (!string.IsNullOrEmpty(_ipPortText))
                CopyRequested?.Invoke(_ipPortText);
        };

        _updateButton = new PillButton
        {
            Text = Loc.T(L.UpdateCheck),
            SurfaceColor = Theme.ButtonBackground,
            Font = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point),
            AccessibleName = Loc.T(L.UpdateCheck),
        };
        _updateButton.Click += (_, _) => UpdateActionRequested?.Invoke();

        _exitButton = new PillButton
        {
            Text = Loc.T(L.ButtonExit),
            NormalColor = Theme.ButtonBackground,
            HoverColor = Color.FromArgb(0x3A, 0x27, 0x2B),
            PressedColor = Color.FromArgb(0x2E, 0x20, 0x23),
            TextColor = Theme.TextSecondary,
            HoverTextColor = Theme.Danger,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point),
        };
        _exitButton.ApplySurface(Theme.Background);
        _exitButton.Click += (_, _) =>
        {
            CommitPortIfEdited();
            ExitRequested?.Invoke();
        };

        Controls.Add(_serverToggle);
        Controls.Add(_speakerToggle);
        Controls.Add(_autostartToggle);
        Controls.Add(_ipSelector);
        Controls.Add(_portBox);
        Controls.Add(_copyButton);
        Controls.Add(_updateButton);
        Controls.Add(_exitButton);

        _copyTimer = new System.Windows.Forms.Timer { Interval = 1600 };
        _copyTimer.Tick += (_, _) =>
        {
            _copyTimer.Stop();
            ResetCopyFeedback();
        };

        UpdateQr();
        Relayout();
    }

    // ------------------------------------------------------------------ Публичное API состояния

    public void SetServerState(bool enabled, ServerPhase phase, string? error)
    {
        bool structural = _serverEnabled != enabled || _phase != phase || _phaseError != error;
        _serverEnabled = enabled;
        _phase = phase;
        _phaseError = error;
        _serverToggle.Checked = enabled;
        if (structural)
            Relayout();
        else
            Invalidate();
    }

    public void SetBackend(bool ok, string? displayName, string? captureName, string? error)
    {
        if (_backendOk == ok && _backendDisplay == displayName && _backendCapture == captureName && _backendError == error)
            return;
        _backendOk = ok;
        _backendDisplay = displayName;
        _backendCapture = captureName;
        _backendError = error;
        Relayout();
    }

    public void SetClient(ClientInfo? client)
    {
        bool structural = (_client == null) != (client == null) || _client?.DisplayName != client?.DisplayName || _client?.RemoteAddress != client?.RemoteAddress;
        _client = client;
        if (client == null)
        {
            _level = 0f;
            _pcAudioNegotiated = false;
            _pcAudioRunning = false;
            _pcAudioError = null;
        }
        _speakerToggle.AllowToggle = _client != null && _pcAudioNegotiated;
        if (structural)
            Relayout();
        else
            Invalidate();
    }

    /// <summary>Состояние «Звук на телефон»: согласован ли pcAudio, идёт ли передача, текст ошибки.</summary>
    public void SetPcAudio(bool negotiated, bool running, string? error)
    {
        bool structural = _pcAudioNegotiated != negotiated || _pcAudioRunning != running || _pcAudioError != error;
        _pcAudioNegotiated = negotiated;
        _pcAudioRunning = running;
        _pcAudioError = error;
        _speakerToggle.AllowToggle = _client != null && negotiated;
        _speakerToggle.Checked = running;
        if (structural)
            Relayout();
        else
            InvalidateCard1();
    }

    public bool PcAudioToggleChecked => _speakerToggle.Checked;
    public bool PcAudioToggleEnabled => _speakerToggle.AllowToggle;
    public UpdateUiState UpdateState => _updateState;
    public VirtualCameraPanelState VirtualCameraState => _cameraState;

    public void SetVirtualCameraState(VirtualCameraPanelState state)
    {
        if (_cameraState == state)
            return;
        _cameraState = state;
        Relayout();
    }

    /// <summary>Состояние тумблера «Запуск с Windows» (не вызывает событие AutostartToggleChanged).</summary>
    public void SetAutostart(bool enabled)
    {
        _autostartToggle.Checked = enabled;
    }

    public bool AutostartToggleChecked => _autostartToggle.Checked;

    private string VirtualCameraStatusText() => _cameraState switch
    {
        VirtualCameraPanelState.Streaming => Loc.T(L.VideoStreaming),
        VirtualCameraPanelState.SetupRequired => Loc.T(L.VideoUnavailableSetup),
        VirtualCameraPanelState.Unsupported => Loc.T(L.VideoUnsupported),
        VirtualCameraPanelState.CameraUnavailable => Loc.T(L.VideoCameraUnavailable),
        _ => Loc.T(L.VideoWaiting),
    };

    private Color VirtualCameraStatusColor() => _cameraState switch
    {
        VirtualCameraPanelState.Streaming => Theme.Success,
        VirtualCameraPanelState.SetupRequired => Theme.Danger,
        VirtualCameraPanelState.CameraUnavailable => Theme.Danger,
        VirtualCameraPanelState.Unsupported => Theme.TextMuted,
        _ => Theme.TextMuted,
    };

    /// <summary>Состояние блока «Обновления» (статус + действие).</summary>
    public void SetUpdateState(UpdateUiState state)
    {
        if (_updateState == state)
            return;
        bool structural = _updateState.Phase != state.Phase ||
                          _updateState.Version != state.Version ||
                          _updateState.Progress != state.Progress ||
                          _updateState.ErrorKind != state.ErrorKind ||
                          _updateState.ReleaseUrl != state.ReleaseUrl;
        _updateState = state;
        string action = UpdateActionText();
        _updateButton.Text = action;
        _updateButton.AccessibleName = action;
        _updateButton.Visible = action.Length > 0;
        _updateButton.Enabled = action.Length > 0;
        if (structural)
            Relayout();
        else
            Invalidate();
    }

    public void SetMicActive(bool active)
    {
        if (_micActive == active)
            return;
        _micActive = active;
        if (!active)
            _level = 0f;
        InvalidateCard1();
    }

    public void SetLevel(float level)
    {
        level = Math.Clamp(level, 0f, 1f);
        if (Math.Abs(_level - level) < 0.004f)
            return;
        _level = level;
        InvalidateCard1();
    }

    public void SetAddresses(IReadOnlyList<IpCandidate> candidates, string selectedIp)
    {
        _candidates = candidates;
        _ipSelector.SetItems(candidates.Select(c => c.Address), string.IsNullOrEmpty(selectedIp) ? null : selectedIp);
    }

    public void SetConnection(string ip, int port)
    {
        _selectedIp = ip ?? string.Empty;
        _port = port;
        _ipSelector.SetSelected(string.IsNullOrEmpty(_selectedIp) ? null : _selectedIp);

        string portText = port.ToString(CultureInfo.InvariantCulture);
        if (_portBox.Text != portText)
        {
            _updatingUi = true;
            _portBox.Text = portText;
            _updatingUi = false;
        }
        _portError = null;
        ResetCopyFeedback();
        UpdateQr();
        Relayout();
    }

    public void ShowCopiedFeedback()
    {
        _copyFeedbackShowing = true;
        _copyButton.Text = Loc.T(L.ButtonCopied);
        _copyTimer.Stop();
        _copyTimer.Start();
    }

    private void ResetCopyFeedback()
    {
        if (!_copyFeedbackShowing && _copyButton.Text == Loc.T(L.ButtonCopy))
            return;
        _copyFeedbackShowing = false;
        _copyTimer.Stop();
        _copyButton.Text = Loc.T(L.ButtonCopy);
    }

    // ------------------------------------------------------------------ Показ/скрытие

    public void ShowPanel()
    {
        Relayout();
        var anchor = Screen.FromPoint(Cursor.Position) ?? Screen.PrimaryScreen!;
        var wa = anchor.WorkingArea;
        int pad = Px(10);
        int x = wa.Right - Width - pad;
        int y = wa.Bottom - Height - pad;
        if (y < wa.Top) y = wa.Top;
        if (x < wa.Left) x = wa.Left;
        Location = new Point(x, y);
        Show();
        TopMost = true;
        Activate();
        ForceForeground(Handle);
        ActiveControl = null; // не выделяем текст в поле порта при открытии панели
        PanelShown?.Invoke();
    }

    /// <summary>Надёжный вывод панели на передний план (в т. ч. при запуске из фонового процесса).</summary>
    private static void ForceForeground(IntPtr hWnd)
    {
        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = foreground != IntPtr.Zero ? GetWindowThreadProcessId(foreground, out _) : 0;
        uint currentThread = GetCurrentThreadId();
        bool attached = false;
        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
                attached = AttachThreadInput(currentThread, foregroundThread, true);
            BringWindowToTop(hWnd);
            SetForegroundWindow(hWnd);
        }
        finally
        {
            if (attached)
                AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    public void HidePanel()
    {
        if (!Visible)
            return;
        CommitPortIfEdited();
        _ipSelector.CloseDropDown();
        Hide();
        PanelHidden?.Invoke();
    }

    public void CloseForExit()
    {
        _allowClose = true;
        _ipSelector.CloseDropDown();
        _copyTimer.Stop();
        Close();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!Visible)
            return;
        if (_ipSelector.IsDropDownOpen)
            return;
        HidePanel();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HidePanel();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            HidePanel();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _ipSelector.CloseDropDown();
        base.OnMouseDown(e);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Relayout();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Background);
    }

    // ------------------------------------------------------------------ Ввод IP/порта

    private void OnPortKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            e.Handled = true;
    }

    private void OnPortTextChanged(object? sender, EventArgs e)
    {
        if (_updatingUi)
            return;
        if (_portError != null)
        {
            _portError = null;
            Relayout();
        }
    }

    private void OnPortKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            TryApplyFromInputs();
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            HidePanel();
        }
    }

    private void OnPortLostFocus(object? sender, EventArgs e)
    {
        Invalidate();
        if (_updatingUi || !Visible)
            return;
        string text = _portBox.Text.Trim();
        if (text == _port.ToString(CultureInfo.InvariantCulture) && _portError == null)
            return;
        TryApplyFromInputs();
    }

    private bool TryParsePort(out int port, out string? error)
    {
        string text = _portBox.Text.Trim();
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && AppSettings.IsValidPort(port))
        {
            error = null;
            return true;
        }
        port = 0;
        error = Loc.T(L.PortInvalid);
        return false;
    }

    private void TryApplyFromInputs()
    {
        if (!TryParsePort(out int port, out string? error))
        {
            if (_portError != error)
            {
                _portError = error;
                Relayout();
            }
            return;
        }
        bool hadError = _portError != null;
        _portError = null;
        if (hadError)
            Relayout();
        ConnectionApplyRequested?.Invoke(_ipSelector.SelectedItem ?? string.Empty, port);
    }

    private void CommitPortIfEdited()
    {
        if (_updatingUi)
            return;
        string text = _portBox.Text.Trim();
        if (text == _port.ToString(CultureInfo.InvariantCulture) && _portError == null)
            return;
        TryApplyFromInputs();
    }

    // ------------------------------------------------------------------ QR и текст

    private void UpdateQr()
    {
        _qrBitmap?.Dispose();
        _qrBitmap = null;
        if (string.IsNullOrEmpty(_selectedIp))
        {
            _ipPortText = string.Empty;
            return;
        }
        _ipPortText = $"{_selectedIp}:{_port}";
        try
        {
            _qrBitmap = QrCodeRenderer.Render(QrPayload.Build(_selectedIp, _port));
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Не удалось сгенерировать QR-код: {ex.Message}");
        }
    }

    private string HeaderSubtitle()
    {
        if (_client != null)
            return Loc.T(L.HeaderConnected, _client.DisplayName);
        return _phase switch
        {
            ServerPhase.Listening => Loc.T(L.HeaderWaiting),
            ServerPhase.Error => Loc.T(L.HeaderError),
            _ => _serverEnabled ? Loc.T(L.HeaderServerStopped) : Loc.T(L.HeaderServerOff),
        };
    }

    private string ServerStatusText()
    {
        if (_phase == ServerPhase.Error)
            return _phaseError ?? Loc.T(L.ServerStartErrorFallback);
        if (_phase == ServerPhase.Listening)
            return Loc.T(L.ServerRunningOn, _port);
        return _serverEnabled ? Loc.T(L.ServerStopped) : Loc.T(L.ServerOff);
    }

    private Color ServerStatusColor()
    {
        if (_phase == ServerPhase.Error)
            return Theme.Danger;
        if (_phase == ServerPhase.Listening)
            return Theme.TextSecondary;
        return Theme.TextMuted;
    }

    private string PcAudioStatusText(out Color color)
    {
        if (_client == null)
        {
            color = Theme.TextMuted;
            return Loc.T(L.PcAudioConnectPhone);
        }
        if (!_pcAudioNegotiated)
        {
            color = Theme.TextMuted;
            return Loc.T(L.PcAudioUnsupported);
        }
        if (!_pcAudioRunning && !string.IsNullOrEmpty(_pcAudioError))
        {
            color = Theme.Danger;
            return _pcAudioError!;
        }
        if (_pcAudioRunning)
        {
            color = Theme.Success;
            return Loc.T(L.PcAudioOn);
        }
        color = Theme.TextSecondary;
        return Loc.T(L.PcAudioOff);
    }

    private void InvalidateCard1()
    {
        if (_layout != null)
        {
            var r = Rectangle.Round(_layout.Card1);
            r.Inflate(2, 2);
            Invalidate(r);
        }
        else
        {
            Invalidate();
        }
    }

    private string UpdateStatusText()
    {
        return _updateState.Phase switch
        {
            UpdateUiPhase.Checking => Loc.T(L.UpdateChecking),
            UpdateUiPhase.UpToDate => Loc.T(L.UpdateUpToDate),
            UpdateUiPhase.Available => Loc.T(L.UpdateAvailable, _updateState.Version ?? "?"),
            UpdateUiPhase.Downloading => Loc.T(L.UpdateDownloading, Math.Clamp(_updateState.Progress, 0, 100)),
            UpdateUiPhase.Restarting => Loc.T(L.UpdateRestarting),
            UpdateUiPhase.Error => Loc.T(UpdatePresentation.ErrorKey(_updateState.ErrorKind)),
            _ => Loc.T(L.UpdateIdle, AppInfo.Version),
        };
    }

    private Color UpdateStatusColor()
    {
        return _updateState.Phase switch
        {
            UpdateUiPhase.Available => Theme.Accent,
            UpdateUiPhase.Downloading or UpdateUiPhase.Restarting or UpdateUiPhase.Checking => Theme.Warning,
            UpdateUiPhase.Error => Theme.Danger,
            UpdateUiPhase.UpToDate => Theme.Success,
            _ => Theme.TextSecondary,
        };
    }

    private string UpdateActionText()
    {
        if (_updateState.Phase == UpdateUiPhase.Available)
            return Loc.T(L.UpdateInstall);
        if (UpdatePresentation.OffersReleasePage(_updateState))
            return Loc.T(L.UpdateOpenRelease);
        return _updateState.Phase switch
        {
            UpdateUiPhase.Checking or UpdateUiPhase.Downloading or UpdateUiPhase.Restarting => string.Empty,
            _ => Loc.T(L.UpdateCheck),
        };
    }

    private void LayoutUpdateButton(PanelLayout layout)
    {
        _updateButton.Bounds = layout.UpdateButtonRect;
        string action = UpdateActionText();
        if (_updateButton.Text != action)
            _updateButton.Text = action;
        if (_updateButton.AccessibleName != action)
            _updateButton.AccessibleName = action;
        _updateButton.Visible = action.Length > 0;
        _updateButton.Enabled = action.Length > 0;
    }

    // ------------------------------------------------------------------ Компоновка

    private float S => DeviceDpi / 96f;
    private int Px(float v) => (int)Math.Round(v * S);

    private static int MeasureWrappedHeight(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        var size = TextRenderer.MeasureText(text, font, new Size(Math.Max(10, width), 10000), WrapFlags);
        return Math.Max(size.Height, TextRenderer.MeasureText("Ag", font).Height);
    }

    private PanelLayout GetLayout() => _layout ??= ComputeLayout();

    private void Relayout()
    {
        _layout = null;
        var l = ComputeLayout();
        _layout = l;

        bool wasVisible = Visible;
        int oldRight = Right;
        int oldBottom = Bottom;

        ClientSize = new Size(l.Width, l.Height);
        using (var path = Draw.RoundedRect(new RectangleF(0, 0, l.Width, l.Height), 16f * S))
            Region = new Region(path);

        _serverToggle.Bounds = l.ToggleRect;
        _speakerToggle.Bounds = l.SpeakerToggleRect;
        _autostartToggle.Bounds = l.AutostartToggleRect;
        _ipSelector.Bounds = Rectangle.Round(l.IpHolder);
        _portBox.Bounds = l.PortBox;
        _copyButton.Bounds = Rectangle.Round(l.CopyButton);
        LayoutUpdateButton(l);
        _exitButton.Bounds = Rectangle.Round(l.ExitButton);

        if (wasVisible)
        {
            var wa = Screen.FromControl(this).WorkingArea;
            int left = Math.Max(wa.Left + 4, Math.Min(oldRight - Width, wa.Right - Width - 4));
            int top = Math.Max(wa.Top + 4, Math.Min(oldBottom - Height, wa.Bottom - Height - 4));
            Location = new Point(left, top);
        }

        Invalidate();
    }

    private PanelLayout ComputeLayout()
    {
        float s = S;
        int Sx(float v) => (int)Math.Round(v * s);
        float Rx(float v) => v * s;

        const int logicalWidth = 400;
        int width = Sx(logicalWidth);
        int margin = Sx(20);
        int contentW = width - margin * 2;
        int innerPad = Sx(16);
        int innerX = margin + innerPad;
        int innerW = contentW - innerPad * 2;
        int innerRight = innerX + innerW;

        var l = new PanelLayout { Scale = s, Width = width };

        // ---- Шапка ----
        l.Logo = new RectangleF(Rx(20), Rx(16), Rx(40), Rx(40));
        l.TitleRect = new Rectangle(Sx(70), Sx(12), Sx(220), Sx(30));
        l.VersionRect = new Rectangle(width - margin - Sx(44), Sx(21), Sx(44), Sx(16));
        l.SubtitleDot = new PointF(Rx(75), Rx(48));
        l.SubtitleRect = new Rectangle(Sx(84), Sx(39), Sx(270), Sx(18));

        // ---- Карточка 1: сервер / телефон / виртуальный микрофон ----
        int y = Sx(72);
        int top = y;

        // Сервер
        l.ServerTitleRect = new RectangleF(innerX, y + Rx(14), Rx(200), Rx(22));
        l.ToggleRect = new Rectangle(innerRight - Sx(46), y + Sx(12), Sx(46), Sx(26));
        string serverText = ServerStatusText();
        int serverTextH = MeasureWrappedHeight(serverText, _smallFont, innerW);
        l.ServerStatusRect = new RectangleF(innerX, y + Rx(37), innerW, serverTextH);
        int serverRowH = Sx(37) + serverTextH + Sx(10);
        int div1 = y + serverRowH;
        l.Div1Y = div1 + 0.5f;

        // Телефон
        int phoneTop = div1 + 1;
        l.PhoneLabelRect = new RectangleF(innerX, phoneTop + Rx(10), Rx(180), Rx(14));
        l.PhoneRemoteRect = new RectangleF(innerRight - Rx(150), phoneTop + Rx(10), Rx(150), Rx(14));
        l.PhoneValueRect = new RectangleF(innerX, phoneTop + Rx(26), innerW, Rx(22));
        l.MicDotCenter = new PointF(innerX + Rx(4), phoneTop + Rx(53.5f));
        l.MicTextRect = new RectangleF(innerX + Rx(14), phoneTop + Rx(44), Rx(210), Rx(18));
        l.MeterRect = new RectangleF(innerRight - Rx(84), phoneTop + Rx(49), Rx(84), Rx(6));
        int phoneRowH = Sx(66);
        int div2 = phoneTop + phoneRowH;
        l.Div2Y = div2 + 0.5f;

        // Звук на телефон (pcAudio)
        int speakerTop = div2 + 1;
        l.SpeakerTitleRect = new RectangleF(innerX, speakerTop + Rx(14), Rx(240), Rx(22));
        l.SpeakerToggleRect = new Rectangle(innerRight - Sx(46), speakerTop + Sx(12), Sx(46), Sx(26));
        string pcText = PcAudioStatusText(out Color _);
        int pcTextH = MeasureWrappedHeight(pcText, _smallFont, innerW - 14);
        l.PcAudioStatusRect = new RectangleF(innerX + Rx(14), speakerTop + Rx(37), innerW - Rx(14), pcTextH);
        float pcLineH = MeasureWrappedHeight("Ag", _smallFont, 200);
        l.PcAudioDotCenter = new PointF(innerX + Rx(4), speakerTop + Sx(37) + pcLineH / 2f);
        int speakerRowH = Sx(37) + pcTextH + Sx(10);
        int div3 = speakerTop + speakerRowH;
        l.Div3Y = div3 + 0.5f;

        // Виртуальный микрофон
        int virtTop = div3 + 1;
        l.VirtLabelRect = new RectangleF(innerX, virtTop + Rx(9), Rx(280), Rx(14));
        int virtContentH;
        if (_backendOk)
        {
            l.VirtValueRect = new RectangleF(innerX, virtTop + Rx(25), innerW, Rx(20));
            l.VirtSubRect = new RectangleF(innerX, virtTop + Rx(45), innerW, Rx(14));
            l.VirtErrorRect = RectangleF.Empty;
            virtContentH = Sx(59);
        }
        else
        {
            string err = _backendError ?? VirtualMicBackend.NotFoundMessage;
            int errH = MeasureWrappedHeight(err, _smallFont, innerW);
            l.VirtErrorRect = new RectangleF(innerX, virtTop + Rx(27), innerW, errH);
            l.VirtValueRect = RectangleF.Empty;
            l.VirtSubRect = RectangleF.Empty;
            virtContentH = Sx(27) + errH;
        }
        int virtRowH = virtContentH + Sx(10);
        int div4 = virtTop + virtRowH;
        l.Div4Y = div4 + 0.5f;

        // Виртуальная камера (v2.0.0)
        int cameraTop = div4 + 1;
        l.CameraLabelRect = new RectangleF(innerX, cameraTop + Rx(9), Rx(240), Rx(14));
        string cameraText = VirtualCameraStatusText();
        int cameraTextH = MeasureWrappedHeight(cameraText, _smallFont, innerW - Sx(14));
        float cameraLineH = MeasureWrappedHeight("Ag", _smallFont, 200);
        l.CameraStatusRect = new RectangleF(innerX + Rx(14), cameraTop + Rx(22), innerW - Rx(14), cameraTextH);
        l.CameraDotCenter = new PointF(innerX + Rx(4), cameraTop + Rx(22) + cameraLineH / 2f);
        int cameraRowH = Sx(22) + cameraTextH + Sx(10);
        int div5 = cameraTop + cameraRowH;
        l.Div5Y = div5 + 0.5f;

        // Запуск с Windows (v2.1.0)
        int autostartTop = div5 + 1;
        l.AutostartLabelRect = new RectangleF(innerX, autostartTop + Rx(10), innerW - Rx(60), Rx(22));
        l.AutostartToggleRect = new Rectangle(innerRight - Sx(46), autostartTop + Sx(9), Sx(46), Sx(26));
        int autostartRowH = Sx(44);
        int card1H = serverRowH + 1 + phoneRowH + 1 + speakerRowH + 1 + virtRowH + 1 + cameraRowH + 1 + autostartRowH;
        l.Card1 = new RectangleF(margin, top, contentW, card1H);

        // ---- Карточка 2: подключение ----
        int card2Top = top + card1H + Sx(10);
        l.IpLabelRect = new RectangleF(innerX, card2Top + Rx(37), Rx(200), Rx(14));
        l.PortLabelRect = new RectangleF(innerRight - Rx(102), card2Top + Rx(37), Rx(100), Rx(14));
        l.IpHolder = new RectangleF(innerX, card2Top + Rx(54), Rx(232), Rx(32));
        l.PortHolder = new RectangleF(innerRight - Rx(102), card2Top + Rx(54), Rx(102), Rx(32));
        int tbH = _portBox.PreferredHeight;
        l.PortBox = new Rectangle(
            (int)Math.Round(l.PortHolder.X + Rx(12)),
            (int)Math.Round(l.PortHolder.Y + (l.PortHolder.Height - tbH) / 2f),
            (int)Math.Round(l.PortHolder.Width - Rx(24)),
            tbH);
        l.AddressRect = new RectangleF(innerX, card2Top + Rx(93), innerW - Rx(112), Rx(32));
        l.CopyButton = new RectangleF(innerRight - Rx(104), card2Top + Rx(95), Rx(104), Rx(28));
        int portErrH = 0;
        if (_portError != null)
        {
            portErrH = MeasureWrappedHeight(_portError, _smallFont, innerW);
            l.PortErrorRect = new RectangleF(innerX, card2Top + Rx(127), innerW, portErrH);
        }
        else
        {
            l.PortErrorRect = RectangleF.Empty;
        }
        int card2H = _portError != null ? Sx(127) + portErrH + Sx(8) : Sx(135);
        l.Card2 = new RectangleF(margin, card2Top, contentW, card2H);

        // ---- Обновления ----
        int updateTop = card2Top + card2H + Sx(10);
        l.UpdateTitleRect = new RectangleF(innerX, updateTop + Rx(12), Rx(180), Rx(22));
        l.UpdateButtonRect = new Rectangle(innerRight - Sx(132), updateTop + Sx(10), Sx(132), Sx(28));
        string updateText = UpdateStatusText();
        int updateTextH = MeasureWrappedHeight(updateText, _smallFont, innerW - Sx(14));
        float updateLineH = MeasureWrappedHeight("Ag", _smallFont, 200);
        l.UpdateStatusRect = new RectangleF(innerX + Rx(14), updateTop + Rx(38), innerW - Rx(14), updateTextH);
        l.UpdateDotCenter = new PointF(innerX + Rx(4), updateTop + Rx(38) + updateLineH / 2f);
        int updateCardH = Sx(38) + updateTextH + Sx(10);
        l.UpdateCard = new RectangleF(margin, updateTop, contentW, updateCardH);

        // ---- QR ----
        int qrSize = Sx(228);
        int qrX = (width - qrSize) / 2;
        int qrTop = updateTop + updateCardH + Sx(10);
        l.QrCard = new RectangleF(qrX, qrTop, qrSize, qrSize);
        int qrInset = Sx(14);
        l.QrImage = new RectangleF(qrX + qrInset, qrTop + qrInset, qrSize - qrInset * 2, qrSize - qrInset * 2);
        l.QrCaption = new RectangleF(margin, l.QrCard.Bottom + Sx(8), contentW, Sx(16));

        // ---- Выход ----
        l.ExitButton = new RectangleF(margin, l.QrCaption.Bottom + Sx(12), contentW, Sx(38));
        l.Height = (int)Math.Round(l.ExitButton.Bottom) + Sx(18);
        return l;
    }

    // ------------------------------------------------------------------ Отрисовка

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        float s = S;
        float Rx(float v) => v * s;
        var l = GetLayout();

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        // Внешняя рамка панели
        using (var borderPath = Draw.RoundedRect(new RectangleF(0.5f, 0.5f, l.Width - 1f, l.Height - 1f), Rx(16)))
        using (var borderPen = new Pen(Theme.CardBorder, 1f))
            g.DrawPath(borderPen, borderPath);

        // ---- Шапка ----
        using (var logoPath = Draw.RoundedRect(l.Logo, Rx(12)))
        using (var logoBrush = new LinearGradientBrush(l.Logo, Color.FromArgb(0x5B, 0x9B, 0xFF), Color.FromArgb(0x2A, 0x63, 0xD6), 55f))
            g.FillPath(logoBrush, logoPath);
        Draw.DrawMicGlyph(g, l.Logo, Color.White, s);

        TextRenderer.DrawText(g, "MicBridge", _titleFont, l.TitleRect, Theme.TextPrimary, LeftCenter);
        TextRenderer.DrawText(g, "v" + AppInfo.Version, _labelFont, l.VersionRect, Theme.TextMuted, RightCenter);

        Color statusColor = TrayIconFactory.StatusColor(Status);
        using (var dot = new SolidBrush(statusColor))
            g.FillEllipse(dot, l.SubtitleDot.X - Rx(4), l.SubtitleDot.Y - Rx(4), Rx(8), Rx(8));
        TextRenderer.DrawText(g, HeaderSubtitle(), _bodyFont, l.SubtitleRect, statusColor, LeftCenter | TextFormatFlags.EndEllipsis);

        // ---- Карточка 1 ----
        PaintCard(g, l.Card1, Rx(14));
        float card1Left = l.Card1.X + Rx(16);
        float card1Right = l.Card1.Right - Rx(16);

        TextRenderer.DrawText(g, Loc.T(L.CardServer), _sectionFont, Rectangle.Round(l.ServerTitleRect), Theme.TextPrimary, LeftCenter);
        TextRenderer.DrawText(g, ServerStatusText(), _smallFont, Rectangle.Round(l.ServerStatusRect), ServerStatusColor(), WrapFlags);

        using (var dividerPen = new Pen(Theme.Divider, 1f))
        {
            g.DrawLine(dividerPen, card1Left, l.Div1Y, card1Right, l.Div1Y);
            g.DrawLine(dividerPen, card1Left, l.Div2Y, card1Right, l.Div2Y);
            g.DrawLine(dividerPen, card1Left, l.Div3Y, card1Right, l.Div3Y);
            g.DrawLine(dividerPen, card1Left, l.Div4Y, card1Right, l.Div4Y);
            g.DrawLine(dividerPen, card1Left, l.Div5Y, card1Right, l.Div5Y);
        }

        // Телефон
        TextRenderer.DrawText(g, Loc.T(L.CardPhone), _labelFont, Rectangle.Round(l.PhoneLabelRect), Theme.TextMuted, LeftCenter);
        if (_client != null)
        {
            TextRenderer.DrawText(g, _client.RemoteAddress, _labelFont, Rectangle.Round(l.PhoneRemoteRect), Theme.TextMuted, RightCenter);
            TextRenderer.DrawText(g, _client.DisplayName, _valueFont, Rectangle.Round(l.PhoneValueRect), Theme.TextPrimary, LeftCenter | TextFormatFlags.EndEllipsis);
        }
        else
        {
            TextRenderer.DrawText(g, Loc.T(L.PhoneNotConnected), _valueFont, Rectangle.Round(l.PhoneValueRect), Theme.TextSecondary, LeftCenter);
        }

        Color micColor;
        string micText;
        if (_client == null)
        {
            micText = Loc.T(L.MicWaiting);
            micColor = Theme.TextMuted;
        }
        else if (_micActive)
        {
            micText = Loc.T(L.MicOn);
            micColor = Theme.Success;
        }
        else
        {
            micText = Loc.T(L.MicOff);
            micColor = Theme.TextSecondary;
        }
        using (var micDot = new SolidBrush(micColor))
            g.FillEllipse(micDot, l.MicDotCenter.X - Rx(3.5f), l.MicDotCenter.Y - Rx(3.5f), Rx(7), Rx(7));
        TextRenderer.DrawText(g, micText, _bodyFont, Rectangle.Round(l.MicTextRect), micColor, LeftCenter);

        // Индикатор уровня входящего сигнала
        var meter = l.MeterRect;
        using (var trackPath = Draw.RoundedRect(meter, meter.Height / 2f))
        using (var trackBrush = new SolidBrush(Theme.MeterTrack))
            g.FillPath(trackBrush, trackPath);
        if (_client != null && _micActive && _level > 0.005f)
        {
            float fillWidth = Math.Min(meter.Width, Math.Max(meter.Height, meter.Width * Math.Clamp(_level, 0f, 1f)));
            var fillRect = new RectangleF(meter.X, meter.Y, fillWidth, meter.Height);
            Color levelColor = _level > 0.95f ? Theme.Danger : (_level > 0.8f ? Theme.Warning : Theme.Success);
            using var fillPath = Draw.RoundedRect(fillRect, fillRect.Height / 2f);
            using var fillBrush = new SolidBrush(levelColor);
            g.FillPath(fillBrush, fillPath);
        }

        // Звук на телефон (pcAudio)
        TextRenderer.DrawText(g, Loc.T(L.CardPcAudio), _sectionFont, Rectangle.Round(l.SpeakerTitleRect), Theme.TextPrimary, LeftCenter);
        string pcText = PcAudioStatusText(out Color pcColor);
        using (var pcDot = new SolidBrush(pcColor))
            g.FillEllipse(pcDot, l.PcAudioDotCenter.X - Rx(3.5f), l.PcAudioDotCenter.Y - Rx(3.5f), Rx(7), Rx(7));
        TextRenderer.DrawText(g, pcText, _smallFont, Rectangle.Round(l.PcAudioStatusRect), pcColor, WrapFlags);

        // Виртуальный микрофон
        TextRenderer.DrawText(g, Loc.T(L.CardVirtualMic), _labelFont, Rectangle.Round(l.VirtLabelRect), Theme.TextMuted, LeftCenter);
        if (_backendOk)
        {
            TextRenderer.DrawText(g, _backendDisplay ?? string.Empty, _valueFont, Rectangle.Round(l.VirtValueRect), Theme.TextPrimary, LeftCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _backendCapture ?? string.Empty, _labelFont, Rectangle.Round(l.VirtSubRect), Theme.TextSecondary, LeftCenter | TextFormatFlags.EndEllipsis);
        }
        else
        {
            TextRenderer.DrawText(g, _backendError ?? VirtualMicBackend.NotFoundMessage, _smallFont, Rectangle.Round(l.VirtErrorRect), Theme.Danger, WrapFlags);
        }

        // Виртуальная камера
        TextRenderer.DrawText(g, Loc.T(L.VideoTitle), _labelFont, Rectangle.Round(l.CameraLabelRect), Theme.TextMuted, LeftCenter);
        Color cameraColor = VirtualCameraStatusColor();
        using (var cameraDot = new SolidBrush(cameraColor))
            g.FillEllipse(cameraDot, l.CameraDotCenter.X - Rx(3.5f), l.CameraDotCenter.Y - Rx(3.5f), Rx(7), Rx(7));
        TextRenderer.DrawText(g, VirtualCameraStatusText(), _smallFont, Rectangle.Round(l.CameraStatusRect), cameraColor, WrapFlags);

        // Запуск с Windows
        TextRenderer.DrawText(g, Loc.T(L.AutostartTitle), _bodyFont, Rectangle.Round(l.AutostartLabelRect), Theme.TextPrimary, LeftCenter | TextFormatFlags.EndEllipsis);

        // ---- Карточка 2: подключение ----
        PaintCard(g, l.Card2, Rx(14));
        var card2Title = new Rectangle((int)Math.Round(l.Card2.X + Rx(16)), (int)Math.Round(l.Card2.Y + Rx(12)), Px(220), Px(22));
        TextRenderer.DrawText(g, Loc.T(L.CardConnection), _sectionFont, card2Title, Theme.TextPrimary, LeftCenter);
        TextRenderer.DrawText(g, Loc.T(L.LabelIp), _labelFont, Rectangle.Round(l.IpLabelRect), Theme.TextMuted, LeftCenter);
        TextRenderer.DrawText(g, Loc.T(L.LabelPort), _labelFont, Rectangle.Round(l.PortLabelRect), Theme.TextMuted, LeftCenter);

        // Поле порта (рамка рисуется здесь, сам TextBox внутри без рамки)
        var portRect = l.PortHolder;
        var portBoxRect = new RectangleF(portRect.X + 0.5f, portRect.Y + 0.5f, portRect.Width - 1f, portRect.Height - 1f);
        using (var portPath = Draw.RoundedRect(portBoxRect, Rx(8)))
        using (var portFill = new SolidBrush(Theme.InputBackground))
            g.FillPath(portFill, portPath);
        Color portBorder = _portError != null ? Theme.Danger : (_portBox.Focused ? Theme.Accent : Theme.InputBorder);
        using (var portPath = Draw.RoundedRect(portBoxRect, Rx(8)))
        using (var portPen = new Pen(portBorder, 1f))
            g.DrawPath(portPen, portPath);

        // Строка IP:порт
        bool hasAddress = !string.IsNullOrEmpty(_ipPortText);
        TextRenderer.DrawText(g, hasAddress ? _ipPortText : "—", _addressFont, Rectangle.Round(l.AddressRect),
            hasAddress ? Theme.TextPrimary : Theme.TextSecondary, LeftCenter | TextFormatFlags.EndEllipsis);

        if (_portError != null)
        {
            TextRenderer.DrawText(g, _portError, _smallFont, Rectangle.Round(l.PortErrorRect), Theme.Danger, WrapFlags);
        }

        // ---- Обновления ----
        PaintCard(g, l.UpdateCard, Rx(14));
        TextRenderer.DrawText(g, Loc.T(L.UpdateTitle), _sectionFont, Rectangle.Round(l.UpdateTitleRect), Theme.TextPrimary, LeftCenter);
        Color updateColor = UpdateStatusColor();
        using (var updateDot = new SolidBrush(updateColor))
            g.FillEllipse(updateDot, l.UpdateDotCenter.X - Rx(3.5f), l.UpdateDotCenter.Y - Rx(3.5f), Rx(7), Rx(7));
        TextRenderer.DrawText(g, UpdateStatusText(), _smallFont, Rectangle.Round(l.UpdateStatusRect), updateColor, WrapFlags);

        // ---- QR ----
        var qrCard = l.QrCard;
        using (var qrPath = Draw.RoundedRect(qrCard, Rx(18)))
        using (var white = new SolidBrush(Color.White))
            g.FillPath(white, qrPath);

        if (_qrBitmap != null)
        {
            var oldInterp = g.InterpolationMode;
            var oldOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_qrBitmap, l.QrImage);
            g.InterpolationMode = oldInterp;
            g.PixelOffsetMode = oldOffset;
        }
        else
        {
            TextRenderer.DrawText(g, Loc.T(L.QrNoAddress), _smallFont, Rectangle.Round(l.QrImage), Color.FromArgb(0x60, 0x68, 0x78),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        if (_phase != ServerPhase.Listening)
        {
            using (var veilPath = Draw.RoundedRect(qrCard, Rx(18)))
            using (var veil = new SolidBrush(Color.FromArgb(160, 0x15, 0x17, 0x1C)))
                g.FillPath(veil, veilPath);
            string veilText = _phase == ServerPhase.Error
                ? Loc.T(L.QrServerNotRunning)
                : (_serverEnabled ? Loc.T(L.QrServerStopped) : Loc.T(L.QrServerOff));
            var pill = new RectangleF(qrCard.X + Rx(34), qrCard.Y + qrCard.Height / 2f - Rx(18), qrCard.Width - Rx(68), Rx(36));
            using (var pillPath = Draw.RoundedRect(pill, Rx(10)))
            using (var pillBrush = new SolidBrush(Color.FromArgb(0xF0, 0x1B, 0x1E, 0x25)))
                g.FillPath(pillBrush, pillPath);
            TextRenderer.DrawText(g, veilText, _valueFont, Rectangle.Round(pill), Color.White, CenterFlags);
        }

        TextRenderer.DrawText(g, Loc.T(L.QrCaption), _smallFont, Rectangle.Round(l.QrCaption), Theme.TextSecondary, CenterFlags);
    }

    private static void PaintCard(Graphics g, RectangleF rect, float radius)
    {
        using var path = Draw.RoundedRect(rect, radius);
        using var fill = new SolidBrush(Theme.Card);
        using var pen = new Pen(Theme.CardBorder, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _copyTimer.Dispose();
            _qrBitmap?.Dispose();
            _titleFont.Dispose();
            _sectionFont.Dispose();
            _valueFont.Dispose();
            _bodyFont.Dispose();
            _smallFont.Dispose();
            _labelFont.Dispose();
            _addressFont.Dispose();
            _portFont.Dispose();
            if (_ipSelector.Font != null)
                _ipSelector.Font.Dispose();
            if (_copyButton.Font != null)
                _copyButton.Font.Dispose();
            if (_updateButton.Font != null)
                _updateButton.Font.Dispose();
            if (_exitButton.Font != null)
                _exitButton.Font.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class PanelLayout
    {
        public float Scale;
        public int Width;
        public int Height;
        public RectangleF Logo;
        public Rectangle TitleRect;
        public Rectangle VersionRect;
        public PointF SubtitleDot;
        public Rectangle SubtitleRect;
        public RectangleF Card1;
        public RectangleF Card2;
        public Rectangle ToggleRect;
        public RectangleF ServerTitleRect;
        public RectangleF ServerStatusRect;
        public float Div1Y;
        public float Div2Y;
        public RectangleF PhoneLabelRect;
        public RectangleF PhoneRemoteRect;
        public RectangleF PhoneValueRect;
        public PointF MicDotCenter;
        public RectangleF MicTextRect;
        public RectangleF MeterRect;
        public float Div3Y;
        public RectangleF SpeakerTitleRect;
        public Rectangle SpeakerToggleRect;
        public RectangleF PcAudioStatusRect;
        public PointF PcAudioDotCenter;
        public RectangleF VirtLabelRect;
        public RectangleF VirtValueRect;
        public RectangleF VirtSubRect;
        public RectangleF VirtErrorRect;
        public float Div4Y;
        public RectangleF CameraLabelRect;
        public PointF CameraDotCenter;
        public RectangleF CameraStatusRect;
        public float Div5Y;
        public RectangleF AutostartLabelRect;
        public Rectangle AutostartToggleRect;
        public RectangleF IpLabelRect;
        public RectangleF PortLabelRect;
        public RectangleF IpHolder;
        public RectangleF PortHolder;
        public Rectangle PortBox;
        public RectangleF AddressRect;
        public RectangleF CopyButton;
        public RectangleF PortErrorRect;
        public RectangleF UpdateCard;
        public RectangleF UpdateTitleRect;
        public Rectangle UpdateButtonRect;
        public PointF UpdateDotCenter;
        public RectangleF UpdateStatusRect;
        public RectangleF QrCard;
        public RectangleF QrImage;
        public RectangleF QrCaption;
        public RectangleF ExitButton;
    }
}
