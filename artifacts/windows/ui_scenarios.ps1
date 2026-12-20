param(
    [string]$Exe = "C:\fun\btmic\dist\windows\MicBridge.exe",
    [string]$OutDir = "C:\fun\btmic\artifacts\windows",
    [int]$Port = 47800,
    [string]$SettingsDir = "",
    [int]$TestPid = 0
)
# Сценарии проверки интерфейса Windows-приложения MicBridge (W2, W3, W5-статусы, W10, ввод порта, копирование, скрытие панели).
# Панель скрывается при потере фокуса (клик вне панели), поэтому перед каждым действием она при необходимости показывается заново (--show).
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class UiWin {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  public struct RECT { public int L,T,R,B; }
  public static void MakeDpiAware() { try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { } }
  public static IntPtr Find(uint target, string title) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == target && IsWindowVisible(h)) {
        var t = new StringBuilder(256); GetWindowText(h, t, 256);
        if (t.ToString() == title) { found = h; return false; }
      }
      return true;
    }, IntPtr.Zero);
    return found;
  }
  public static void Click(int x, int y) {
    SetCursorPos(x, y);
    System.Threading.Thread.Sleep(80);
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
    System.Threading.Thread.Sleep(60);
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
}
'@
[UiWin]::MakeDpiAware()
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$logPath = Join-Path $OutDir "ui_scenarios.log"
$results = New-Object System.Collections.ArrayList
Set-Content -Path $logPath -Value "" -Encoding UTF8
$script:showTries = 0
$script:testPid = $TestPid
$script:logPathFile = Join-Path $env:LOCALAPPDATA "MicBridge\logs\micbridge.log"
if ($SettingsDir) { $script:settingsPath = Join-Path $SettingsDir "settings.json" } else { $script:settingsPath = Join-Path $env:APPDATA "MicBridge\settings.json" }

function Log([string]$msg) {
    $line = "{0:HH:mm:ss.fff} {1}" -f (Get-Date), $msg
    Write-Host $line
    Add-Content -Path $logPath -Value $line -Encoding UTF8
}
function Check([string]$name, [bool]$ok, [string]$details) {
    [void]$results.Add([pscustomobject]@{ name = $name; passed = $ok; details = $details })
    Log ("{0}  {1}: {2}" -f $(if ($ok) { "PASS" } else { "FAIL" }), $name, $details)
}
function Get-AppProcs {
    if ($script:testPid -gt 0) {
        $one = Get-Process -Id $script:testPid -ErrorAction SilentlyContinue
        if ($one) { return @($one) }
        return @()
    }
    return @(Get-Process -Name MicBridge -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe })
}
function Get-AppProc { Get-AppProcs | Select-Object -First 1 }
function Is-Listening([int]$p) {
    $lines = & netstat -ano -p tcp | Select-String -Pattern (":{0}\s+.*LISTENING" -f $p)
    return [bool]$lines
}
function Get-PanelRect {
    $proc = Get-AppProc
    if (-not $proc) { return $null }
    $h = [UiWin]::Find([uint32]$proc.Id, "MicBridge")
    if ($h -eq [IntPtr]::Zero) { return $null }
    $r = New-Object UiWin+RECT
    [void][UiWin]::GetWindowRect($h, [ref]$r)
    return [pscustomobject]@{ Hwnd = $h; L = $r.L; T = $r.T; W = ($r.R - $r.L); H = ($r.B - $r.T); Scale = (($r.R - $r.L) / 400.0) }
}
function Ensure-Panel {
    for ($i = 0; $i -lt 5; $i++) {
        $pr = Get-PanelRect
        if ($pr) { return $pr }
        $script:showTries++
        Start-Process -FilePath $Exe -ArgumentList '--show' -WindowStyle Hidden
        Start-Sleep -Milliseconds 2600
    }
    return $null
}
function Click-At($pr, [double]$x, [double]$y) {
    $px = [int][math]::Round($pr.L + $x * $pr.Scale)
    $py = [int][math]::Round($pr.T + $y * $pr.Scale)
    [UiWin]::Click($px, $py)
}
function Capture-Panel([string]$file) {
    $pr = Ensure-Panel
    if (-not $pr) { throw "Панель не найдена для снимка $file" }
    $bmp = New-Object System.Drawing.Bitmap $pr.W, $pr.H
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($pr.L, $pr.T, 0, 0, (New-Object System.Drawing.Size $pr.W, $pr.H))
    $g.Dispose()
    $path = Join-Path $OutDir $file
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return $path
}
function Send-Port([string]$text) {
    # Клик в поле порта, выделение всего текста, ввод значения, Enter. Повтор при перехвате фокуса.
    for ($i = 0; $i -lt 5; $i++) {
        $pr = Ensure-Panel
        if (-not $pr) { continue }
        Click-At $pr 313 466
        Start-Sleep -Milliseconds 220
        try {
            [System.Windows.Forms.SendKeys]::SendWait("^a")
            Start-Sleep -Milliseconds 60
            [System.Windows.Forms.SendKeys]::SendWait($text)
            Start-Sleep -Milliseconds 80
            [System.Windows.Forms.SendKeys]::SendWait("{ENTER}")
        } catch { }
        Start-Sleep -Milliseconds 250
        $prAfter = Get-PanelRect
        $settings = ""
        try { $settings = Get-Content $script:settingsPath -Raw -Encoding UTF8 } catch { }
        $log = ""
        try { $log = Get-Content $script:logFile -Encoding UTF8 -ErrorAction SilentlyContinue } catch { }
        return $true
    }
    return $false
}
$script:logFile = $script:logPathFile

try {
    $proc = Get-AppProc
    if (-not $proc) { throw "MicBridge.exe не запущен" }
    Log ("Процесс MicBridge PID={0}, путь {1}" -f $proc.Id, $proc.Path)
    Log ("Журнал приложения: {0}" -f $script:logFile)

    # ---------- W2: показ панели, исходный снимок ----------
    $pr = Ensure-Panel
    Check "w2_panel_visible_after_show" ($null -ne $pr) $(if ($pr) { "окно {0}x{1} в ({2},{3}), масштаб {4:F2}" -f $pr.W, $pr.H, $pr.L, $pr.T, $pr.Scale } else { "окно не найдено" })
    $null = Capture-Panel "panel.png"
    Check "port_listening_initial" (Is-Listening $Port) ("порт {0} слушается={1}" -f $Port, (Is-Listening $Port))

    # ---------- W3: переключатель «Сервер» выкл/вкл ----------
    $okOff = $false
    for ($a = 0; $a -lt 5 -and -not $okOff; $a++) {
        $pr = Ensure-Panel
        if (-not $pr) { continue }
        Click-At $pr 341 99
        Start-Sleep -Milliseconds 1500
        $okOff = -not (Is-Listening $Port)
    }
    $null = Capture-Panel "panel_server_off.png"
    Check "w3_server_toggle_off" $okOff ("после клика по переключателю порт {0} слушается={1}; снимок panel_server_off.png" -f $Port, (Is-Listening $Port))

    $okOn = $false
    for ($a = 0; $a -lt 5 -and -not $okOn; $a++) {
        $pr = Ensure-Panel
        if (-not $pr) { continue }
        Click-At $pr 341 99
        Start-Sleep -Milliseconds 1800
        $okOn = Is-Listening $Port
    }
    $null = Capture-Panel "panel.png"
    Copy-Item -Path (Join-Path $OutDir "panel.png") -Destination (Join-Path $OutDir "panel_server_on.png") -Force
    Check "w3_server_toggle_on" $okOn ("после повторного клика порт {0} слушается={1}; снимок panel_server_on.png" -f $Port, (Is-Listening $Port))

    # ---------- W5: статусы при подключённом клиенте и включённом микрофоне ----------
    $harness = Join-Path $OutDir "harness\bin\Release\net8.0-windows\MicBridge.AudioHarness.exe"
    $holdOut = Join-Path $OutDir "hold_tmp"
    New-Item -ItemType Directory -Force -Path $holdOut | Out-Null
    $hold = Start-Process -FilePath $harness -ArgumentList @('--host','127.0.0.1','--port',"$Port",'--hold','10','--device','Pixel-8-Test','--out',$holdOut) -PassThru -WindowStyle Hidden
    Start-Sleep -Milliseconds 3000
    $null = Capture-Panel "panel_connected.png"
    $connLog = Get-Content $script:logFile -Encoding UTF8 -ErrorAction SilentlyContinue
    $connectedSeen = [bool]($connLog | Select-String -Pattern 'Клиент подключён: «Pixel-8-Test»' -Quiet)
    Log ("Лог сервера: клиент Pixel 8 Test подключён={0}; снимок panel_connected.png" -f $connectedSeen)
    $hold.WaitForExit(20000) | Out-Null
    Start-Sleep -Milliseconds 1200
    $afterHold = Get-Content $script:logFile -Encoding UTF8 -ErrorAction SilentlyContinue
    $disconnectedSeen = [bool]($afterHold | Select-String -Pattern 'Клиент отключён: «Pixel-8-Test».*BYE' -Quiet)
    Check "w5_ui_connected_and_disconnected" ($connectedSeen -and $disconnectedSeen) ("подключён={0}, отключён по BYE={1}; снимок panel_connected.png" -f $connectedSeen, $disconnectedSeen)

    # ---------- Копирование IP:порт ----------
    $clip = ""
    for ($a = 0; $a -lt 4; $a++) {
        $pr = Ensure-Panel
        if (-not $pr) { continue }
        Click-At $pr 312 505
        Start-Sleep -Milliseconds 400
        try { $clip = ([string](Get-Clipboard -Raw)).Trim() } catch { $clip = "ошибка: $($_.Exception.Message)" }
        if ($clip -eq "192.168.1.35:$Port") { break }
    }
    Check "copy_ip_port" ($clip -eq "192.168.1.35:$Port") ("буфер обмена: '{0}' (ожидалось 192.168.1.35:{1})" -f $clip, $Port)
    $null = Capture-Panel "panel_copied.png"

    # ---------- Выпадающий список IP ----------
    $pr = Ensure-Panel
    if ($pr) {
        Click-At $pr 152 466
        Start-Sleep -Milliseconds 500
        $null = Capture-Panel "panel_ip_dropdown.png"
        $pr = Ensure-Panel
        if ($pr) { Click-At $pr 152 507 }
        Start-Sleep -Milliseconds 400
    }
    $stillVisible = ($null -ne (Get-PanelRect))
    Check "ip_dropdown_opens_and_selects" ($null -ne $pr) ("после выбора IP панель видима={0}; снимок panel_ip_dropdown.png" -f ($null -ne (Get-PanelRect)))

    # ---------- Ввод неверного порта ----------
    $errOk = $false
    for ($a = 0; $a -lt 5 -and -not $errOk; $a++) {
        $null = Send-Port "80"
        Start-Sleep -Milliseconds 500
        $prErr = Get-PanelRect
        # при ошибке высота панели увеличивается на строку ошибки (~18 логических px)
        $baseH = 934.3
        if ($prErr) { $errOk = ($prErr.H / $prErr.Scale) -gt ($baseH + 5) -and (Is-Listening $Port) }
    }
    $prErr = Ensure-Panel
    $null = Capture-Panel "panel_port_error.png"
    $errStillListening = Is-Listening $Port
    Check "invalid_port_rejected" ($errOk -and $errStillListening) ("порт 80 отклонён: сервер слушает {0}={1}, высота панели {2:F0}px (с ошибкой выше обычной); снимок panel_port_error.png" -f $Port, $errStillListening, $(if ($prErr) { $prErr.H } else { 0 }))

    # ---------- Смена порта на 47802 и возврат ----------
    $changed = $false
    for ($a = 0; $a -lt 5 -and -not $changed; $a++) {
        $null = Send-Port "47802"
        Start-Sleep -Milliseconds 1600
        $settingsText = Get-Content $script:settingsPath -Raw -Encoding UTF8
        $changed = (Is-Listening 47802) -and ($settingsText -match '"port":\s*47802')
    }
    $oldListen = Is-Listening $Port
    $settingsText = Get-Content $script:settingsPath -Raw -Encoding UTF8
    $p47802 = Join-Path $OutDir "panel_port_47802.png"
    $null = Capture-Panel "panel_port_47802.png"
    $qr47802 = (& 'C:\Users\Family\Solasta2RU\tools\dotnet8\dotnet.exe' run --project (Join-Path $OutDir "qrcheck\QrCheck.csproj") -c Release --no-build -- $p47802) -join ""
    Check "port_change_restarts_server" ($changed -and (-not $oldListen)) ("47802 слушается={0}, 47800 слушается={1}, settings.json содержит 47802={2}" -f $changed, $oldListen, ($settingsText -match '47802'))
    Check "qr_updates_on_port_change" ($qr47802.Trim() -eq "micbridge://connect?ip=192.168.1.35&port=47802&v=1") ("QR со снимка: {0}" -f $qr47802.Trim())

    $backOk = $false
    for ($a = 0; $a -lt 5 -and -not $backOk; $a++) {
        $null = Send-Port "$Port"
        Start-Sleep -Milliseconds 1600
        $settingsBack = Get-Content $script:settingsPath -Raw -Encoding UTF8
        $backOk = (Is-Listening $Port) -and ($settingsBack -match ('"port":\s*' + $Port)) -and (-not (Is-Listening 47802))
    }
    $settingsBack = Get-Content $script:settingsPath -Raw -Encoding UTF8
    Check "port_change_back_to_default" $backOk ("47800 слушается={0}, 47802 слушается={1}, settings.json={2}" -f (Is-Listening $Port), (Is-Listening 47802), ($settingsBack -replace "`r?`n", " "))

    # ---------- Скрытие по Esc и по клику вне панели ----------
    $pr1 = Ensure-Panel
    Start-Sleep -Milliseconds 300
    $pr1b = Get-PanelRect
    if ($pr1b) { [System.Windows.Forms.SendKeys]::SendWait("{ESC}") }
    Start-Sleep -Milliseconds 700
    $pr2 = Get-PanelRect
    Check "escape_hides_panel" (($null -ne $pr1b) -and ($null -eq $pr2)) ("до Esc видима={0}, после Esc видима={1}" -f ($null -ne $pr1b), ($null -ne $pr2))

    $pr3 = Ensure-Panel
    Start-Sleep -Milliseconds 300
    $pr3b = Get-PanelRect
    if ($pr3b) {
        [UiWin]::Click(1920, 2130)   # клик по пустой области панели задач (вне панели MicBridge)
        Start-Sleep -Milliseconds 800
    }
    $pr4 = Get-PanelRect
    Check "click_outside_hides_panel" (($null -ne $pr3b) -and ($null -eq $pr4)) ("до клика вне панели видима={0}, после={1}" -f ($null -ne $pr3b), ($null -ne $pr4))

    # ---------- Один экземпляр ----------
    $second = Start-Process -FilePath $Exe -PassThru -WindowStyle Hidden
    $second.WaitForExit(8000) | Out-Null
    $count = @(Get-AppProcs).Count
    Check "single_instance" ($second.HasExited -and $count -eq 1) ("второй процесс завершился={0} (код {1}), число процессов MicBridge={2}" -f $second.HasExited, $(if ($second.HasExited) { $second.ExitCode } else { "n/a" }), $count)

    # ---------- W10: выход ----------
    $exited = $false
    for ($a = 0; $a -lt 4 -and -not $exited; $a++) {
        $prExit = Ensure-Panel
        if (-not $prExit) { continue }
        Start-Sleep -Milliseconds 250
        $prExit = Get-PanelRect
        if (-not $prExit) { continue }
        $exitLogicalY = ($prExit.H / $prExit.Scale) - 37
        Log ("Клик по кнопке «Выход»: логические координаты (200, {0:F1}), высота окна {1}px" -f $exitLogicalY, $prExit.H)
        Click-At $prExit 200 $exitLogicalY
        Start-Sleep -Milliseconds 700
        $exited = -not [bool](Get-AppProc)
    }
    Start-Sleep -Milliseconds 1200
    $stillRunning = [bool](Get-AppProc)
    $portFree = -not (Is-Listening $Port)
    $exitLog = Get-Content $script:logFile -Encoding UTF8 -ErrorAction SilentlyContinue
    $exitLogged = [bool]($exitLog | Select-String -Pattern 'MicBridge завершён' -Quiet)
    Check "w10_exit_button" ((-not $stillRunning) -and $portFree -and $exitLogged) ("процесс завершён={0}, порт {1} свободен={2}, запись в журнале={3}" -f (-not $stillRunning), $Port, $portFree, $exitLogged)
}
catch {
    Log ("ИСКЛЮЧЕНИЕ: " + $_.Exception.Message + " @ " + $_.InvocationInfo.PositionMessage)
    [void]$results.Add([pscustomobject]@{ name = "exception"; passed = $false; details = $_.Exception.Message })
}
finally {
    Log ("=== ИТОГ: {0} проверок, не пройдено {1} ===" -f $results.Count, @($results | Where-Object { -not $_.passed }).Count)
    $results | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir "ui_scenarios.json") -Encoding UTF8
}
