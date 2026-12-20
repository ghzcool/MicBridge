using MicBridge.Setup.Core;

namespace MicBridge.Setup.UI;

internal sealed class SetupForm : Form
{
    private readonly SetupEngine _engine = new();

    private readonly Label _statusDot = new();
    private readonly Label _statusLabel = new();
    private readonly Label _endpointsLabel = new();
    private readonly Label _deviceLabel = new();
    private readonly Label _serviceLabel = new();
    private readonly Label _packageLabel = new();
    private readonly Label _resourcesLabel = new();
    private readonly Label _signatureLabel = new();
    private readonly Label _cameraLabel = new();
    private readonly Label _problemLabel = new();
    private readonly Label _repairLabel = new();
    private readonly Label _resultLabel = new();
    private readonly TextBox _logBox = new();
    private readonly ThemeButton _installButton = new();
    private readonly ThemeButton _uninstallButton = new();
    private readonly ThemeButton _closeButton = new();

    private DriverStatusSnapshot? _status;
    private bool _busy;

    public SetupForm()
    {
        Text = SetupConstants.WindowTitle;
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
        ClientSize = new Size(780, 660);
        MinimumSize = new Size(740, 600);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        DoubleBuffered = true;

        BuildLayout();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Padding = new Padding(20, 18, 20, 18),
            ColumnCount = 1,
            RowCount = 6
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Header
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = Loc.T("app.title"),
            Font = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point),
            ForeColor = Theme.TextPrimary,
            BackColor = Theme.Background,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };
        var subtitle = new Label
        {
            Text = Loc.Format("app.subtitle", SetupConstants.Version),
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Background,
            AutoSize = true,
            Margin = new Padding(0)
        };
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(subtitle, 0, 1);
        root.Controls.Add(header, 0, 0);

        // Status card
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 14, 0, 0)
        };
        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 13,
            Margin = new Padding(0),
            BackColor = Theme.Card
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (int i = 0; i < 13; i++)
            statusLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Label heading = CreateCardLabel(Loc.T("status.heading"), bold: true);

        var statusRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 4),
            BackColor = Theme.Card
        };
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        _statusDot.Text = "●";
        _statusDot.Font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
        _statusDot.ForeColor = Theme.Warning;
        _statusDot.BackColor = Theme.Card;
        _statusDot.AutoSize = true;
        _statusDot.Margin = new Padding(0, 1, 6, 0);
        _statusLabel.Text = Loc.T("status.checking");
        _statusLabel.Font = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        _statusLabel.ForeColor = Theme.TextSecondary;
        _statusLabel.BackColor = Theme.Card;
        _statusLabel.AutoSize = true;
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.Margin = new Padding(0, 1, 0, 0);
        statusRow.Controls.Add(_statusDot, 0, 0);
        statusRow.Controls.Add(_statusLabel, 1, 0);

        ConfigureDetailLabel(_endpointsLabel);
        ConfigureDetailLabel(_deviceLabel);
        ConfigureDetailLabel(_serviceLabel);
        ConfigureDetailLabel(_packageLabel);
        ConfigureDetailLabel(_resourcesLabel);
        ConfigureDetailLabel(_signatureLabel);
        ConfigureDetailLabel(_cameraLabel);
        ConfigureDetailLabel(_problemLabel);
        ConfigureDetailLabel(_repairLabel);

        _problemLabel.Visible = false;
        _problemLabel.ForeColor = Theme.Warning;
        _repairLabel.Visible = false;
        _repairLabel.ForeColor = Theme.Warning;

        statusLayout.Controls.Add(heading, 0, 0);
        statusLayout.Controls.Add(statusRow, 0, 1);
        statusLayout.Controls.Add(_endpointsLabel, 0, 2);
        statusLayout.Controls.Add(_deviceLabel, 0, 3);
        statusLayout.Controls.Add(_serviceLabel, 0, 4);
        statusLayout.Controls.Add(_packageLabel, 0, 5);
        statusLayout.Controls.Add(_resourcesLabel, 0, 6);
        statusLayout.Controls.Add(_signatureLabel, 0, 7);
        statusLayout.Controls.Add(_cameraLabel, 0, 8);
        statusLayout.Controls.Add(_problemLabel, 0, 9);
        statusLayout.Controls.Add(_repairLabel, 0, 10);

        card.Controls.Add(statusLayout);
        root.Controls.Add(card, 0, 1);

        // Buttons
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Background,
            Margin = new Padding(0, 14, 0, 0)
        };

        _installButton.Text = Loc.T("btn.install");
        _installButton.Size = new Size(170, 38);
        _installButton.NormalColor = Theme.Accent;
        _installButton.HoverColor = Theme.AccentHover;
        _installButton.PressedColor = Theme.AccentPressed;
        _installButton.DisabledColor = Color.FromArgb(0x2C, 0x3B, 0x5C);
        _installButton.ForeColor = Theme.AccentText;
        _installButton.Margin = new Padding(8, 0, 0, 0);
        _installButton.Click += InstallButton_Click;

        _uninstallButton.Text = Loc.T("btn.uninstall");
        _uninstallButton.Size = new Size(150, 38);
        _uninstallButton.NormalColor = Theme.DangerButtonBackground;
        _uninstallButton.HoverColor = Theme.DangerButtonHover;
        _uninstallButton.PressedColor = Theme.DangerButtonPressed;
        _uninstallButton.BorderColor = Color.FromArgb(0x5A, 0x33, 0x38);
        _uninstallButton.ForeColor = Theme.Danger;
        _uninstallButton.Margin = new Padding(8, 0, 0, 0);
        _uninstallButton.Click += UninstallButton_Click;

        _closeButton.Text = Loc.T("btn.close");
        _closeButton.Size = new Size(120, 38);
        _closeButton.NormalColor = Theme.ButtonBackground;
        _closeButton.HoverColor = Theme.ButtonHover;
        _closeButton.PressedColor = Theme.ButtonPressed;
        _closeButton.BorderColor = Theme.CardBorder;
        _closeButton.ForeColor = Theme.TextPrimary;
        _closeButton.Margin = new Padding(0);
        _closeButton.Click += (_, _) => Close();

        buttons.Controls.Add(_closeButton);
        buttons.Controls.Add(_uninstallButton);
        buttons.Controls.Add(_installButton);
        root.Controls.Add(buttons, 0, 2);

        // Result message
        _resultLabel.Text = string.Empty;
        _resultLabel.ForeColor = Theme.TextSecondary;
        _resultLabel.BackColor = Theme.Background;
        _resultLabel.AutoSize = true;
        _resultLabel.MaximumSize = new Size(640, 0);
        _resultLabel.Margin = new Padding(0, 10, 0, 0);
        _resultLabel.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);
        root.Controls.Add(_resultLabel, 0, 3);

        // Log heading
        var logHeading = new Label
        {
            Text = Loc.T("log.heading"),
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Background,
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point),
            Margin = new Padding(0, 12, 0, 6)
        };
        root.Controls.Add(logHeading, 0, 4);

        // Log box
        _logBox.Dock = DockStyle.Fill;
        _logBox.Multiline = true;
        _logBox.ReadOnly = true;
        _logBox.ScrollBars = ScrollBars.Vertical;
        _logBox.WordWrap = true;
        _logBox.BackColor = Theme.InputBackground;
        _logBox.ForeColor = Theme.TextSecondary;
        _logBox.BorderStyle = BorderStyle.FixedSingle;
        _logBox.Font = new Font("Consolas", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
        _logBox.Margin = new Padding(0);
        _logBox.TabStop = false;
        root.Controls.Add(_logBox, 0, 5);

        Controls.Add(root);
    }

    private static Label CreateCardLabel(string text, bool bold)
    {
        return new Label
        {
            Text = text,
            ForeColor = bold ? Theme.TextPrimary : Theme.TextSecondary,
            BackColor = Theme.Card,
            AutoSize = true,
            MaximumSize = new Size(640, 0),
            Font = new Font("Segoe UI", bold ? 10f : 9.5f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point),
            Margin = new Padding(0, 0, 0, 2)
        };
    }

    private static void ConfigureDetailLabel(Label label)
    {
        label.ForeColor = Theme.TextSecondary;
        label.BackColor = Theme.Card;
        label.AutoSize = true;
        label.MaximumSize = new Size(640, 0);
        label.Margin = new Padding(0, 3, 0, 0);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        SetupLog.Info("UI opened");
        AppendLog($"Log: {SetupLog.LogPath}");
        await RefreshStatusAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }
        base.OnFormClosing(e);
    }

    private async Task RefreshStatusAsync()
    {
        if (IsDisposed)
            return;

        _statusDot.ForeColor = Theme.Warning;
        _statusLabel.ForeColor = Theme.TextSecondary;
        _statusLabel.Text = Loc.T("status.checking");
        UpdateButtons();

        try
        {
            DriverStatusSnapshot status = await Task.Run(() => _engine.GetStatus(verifySignature: true));
            if (IsDisposed)
                return;
            _status = status;
            ApplyStatus(status);
        }
        catch (Exception ex)
        {
            SetupLog.Error("Status refresh failed", ex);
            if (IsDisposed)
                return;
            _status = null;
            _statusDot.ForeColor = Theme.Danger;
            _statusLabel.ForeColor = Theme.Danger;
            _statusLabel.Text = Loc.Format("msg.unexpected", ex.Message);
        }
        finally
        {
            if (!IsDisposed)
                UpdateButtons();
        }
    }

    private void ApplyStatus(DriverStatusSnapshot status)
    {
        string yesNo(bool value) => Loc.T(value ? "status.yes" : "status.no");

        if (status.Conflict)
        {
            _statusDot.ForeColor = Theme.Danger;
            _statusLabel.ForeColor = Theme.Danger;
            _statusLabel.Text = Loc.T("status.conflict");
        }
        else if (status.Installed)
        {
            _statusDot.ForeColor = Theme.Success;
            _statusLabel.ForeColor = Theme.Success;
            _statusLabel.Text = Loc.T("status.installed");
        }
        else if (status.RepairNeeded)
        {
            _statusDot.ForeColor = Theme.Warning;
            _statusLabel.ForeColor = Theme.Warning;
            _statusLabel.Text = Loc.T("status.installedRepair");
        }
        else
        {
            _statusDot.ForeColor = Theme.Stopped;
            _statusLabel.ForeColor = Theme.TextSecondary;
            _statusLabel.Text = Loc.T("status.notInstalled");
        }

        _endpointsLabel.Text = Loc.Format(
            "status.endpoints",
            yesNo(status.Endpoints.UnitraSpeaker),
            yesNo(status.Endpoints.UnitraMicrophone));
        _deviceLabel.Text = Loc.Format(
            "status.device",
            status.DevicePresent
                ? Loc.Format("status.devicePresent", status.DeviceInstanceId ?? SetupConstants.HardwareId)
                : Loc.T("status.deviceNotFound"));
        _serviceLabel.Text = Loc.Format(
            "status.service",
            Loc.T(status.ServicePresent ? "status.servicePresent" : "status.serviceMissing"));
        _packageLabel.Text = Loc.Format(
            "status.package",
            status.PackageName,
            status.PackageVersion,
            status.Signer);
        _resourcesLabel.Text = Loc.T(status.ResourcesValid ? "status.resourcesOk" : "status.resourcesBad");
        _resourcesLabel.ForeColor = status.ResourcesValid ? Theme.Success : Theme.Danger;
        _signatureLabel.Text = status.SignatureValid switch
        {
            true => Loc.Format("status.signatureOk", status.Signer),
            false => Loc.T("status.signatureBad"),
            null => Loc.T("status.signatureUnknown")
        };
        _signatureLabel.ForeColor = status.SignatureValid == true
            ? Theme.Success
            : status.SignatureValid == false
                ? Theme.Warning
                : Theme.TextMuted;

        _cameraLabel.Text = Loc.Format("status.camera", VirtualCameraClassifier.StatusText(status.VirtualCamera));
        _cameraLabel.ForeColor = status.VirtualCamera.Status switch
        {
            VirtualCameraState.Installed => Theme.Success,
            VirtualCameraState.NotFound => Theme.Stopped,
            _ => Theme.Warning
        };

        _problemLabel.Visible = status.DeviceProblem != 0;
        _problemLabel.Text = Loc.Format("status.deviceProblem", status.DeviceProblem);
        _repairLabel.Visible = status.RepairNeeded;
        _repairLabel.Text = Loc.T("status.repairHint");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool busy = _busy;
        DriverStatusSnapshot? status = _status;

        _installButton.Text = busy
            ? Loc.T("btn.working")
            : Loc.T(status?.Installed == true ? "btn.reinstall" : "btn.install");
        _installButton.Enabled = !busy && status is not null && !status.Conflict;
        _uninstallButton.Text = Loc.T("btn.uninstall");
        _uninstallButton.Enabled = !busy && status is not null && !status.Conflict &&
                                   (status.Installed || status.DevicePresent || status.UnitraPackagePresent ||
                                    status.VirtualCamera.DllPresent || status.VirtualCamera.ComRegistered ||
                                    status.VirtualCamera.Status != VirtualCameraState.NotFound);
        _closeButton.Enabled = !busy;
    }

    private async void InstallButton_Click(object? sender, EventArgs e)
    {
        if (_busy)
            return;

        bool forceReinstall = _status?.Installed == true;
        await RunOperationAsync(
            Loc.T(forceReinstall ? "btn.reinstall" : "btn.install"),
            progress => _engine.Install(forceReinstall, progress));
    }

    private async void UninstallButton_Click(object? sender, EventArgs e)
    {
        if (_busy)
            return;

        DialogResult answer = MessageBox.Show(
            this,
            Loc.T("confirm.uninstall.text"),
            Loc.T("confirm.uninstall.title"),
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;

        await RunOperationAsync(
            Loc.T("btn.uninstall"),
            progress => _engine.Uninstall(progress));
    }

    private async Task RunOperationAsync(string title, Func<IProgress<string>, SetupOutcome> operation)
    {
        if (_busy)
            return;

        _busy = true;
        UpdateButtons();
        _resultLabel.ForeColor = Theme.TextSecondary;
        _resultLabel.Text = Loc.T("btn.working");
        AppendLog("--- " + title + " ---");

        try
        {
            var progress = new Progress<string>(AppendLog);
            SetupOutcome outcome = await Task.Run(() => operation(progress));

            string line = outcome.Message;
            if (!string.IsNullOrWhiteSpace(outcome.Detail) &&
                !outcome.Message.Contains(outcome.Detail, StringComparison.Ordinal))
            {
                line += " (" + outcome.Detail + ")";
            }
            AppendLog(line);
            if (!string.IsNullOrWhiteSpace(outcome.Warning))
                AppendLog(outcome.Warning);
            SetupLog.Info($"UI outcome: {outcome.Kind} (exit code {outcome.Code}): {outcome.Message}" +
                          (string.IsNullOrWhiteSpace(outcome.Warning) ? string.Empty : " | " + outcome.Warning));

            _resultLabel.Text = string.IsNullOrWhiteSpace(outcome.Warning)
                ? outcome.Message
                : outcome.Message + Environment.NewLine + outcome.Warning;
            _resultLabel.ForeColor = !string.IsNullOrWhiteSpace(outcome.Warning)
                ? Theme.Warning
                : outcome.ExitCode switch
                {
                    SetupExitCode.Success => Theme.Success,
                    SetupExitCode.RebootRequired => Theme.Warning,
                    SetupExitCode.Conflict => Theme.Warning,
                    _ => Theme.Danger
                };
        }
        catch (Exception ex)
        {
            SetupLog.Error("UI operation failed", ex);
            string message = Loc.Format("msg.unexpected", ex.Message);
            AppendLog(message);
            _resultLabel.Text = message;
            _resultLabel.ForeColor = Theme.Danger;
        }
        finally
        {
            await RefreshStatusAsync();
            _busy = false;
            if (!IsDisposed)
                UpdateButtons();
        }
    }

    private void AppendLog(string message)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(AppendLog), message); } catch { }
            return;
        }
        try
        {
            _logBox.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch
        {
            // Ignore UI logging issues while closing.
        }
    }
}
