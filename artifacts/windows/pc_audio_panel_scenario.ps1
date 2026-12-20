param(
    [string]$Exe = "C:\fun\btmic\dist\windows\MicBridge.exe",
    [string]$Harness = "C:\fun\btmic\artifacts\windows\pc_audio_harness\bin\Release\net8.0-windows\MicBridge.PcAudioHarness.exe",
    [string]$OutDir = "C:\fun\btmic\artifacts\windows",
    [int]$Port = 47800,
    [string]$Device = "Steam Streaming Microphone",
    [string]$SettingsDir = "",
    [string]$InstanceSuffix = ""
)
# UI-сценарий «Звук на телефон»: тумблер в панели Windows и запрос SPEAKER от клиента.
# Запускает приложение с MICBRIDGE_PC_AUDIO_DEVICE, подключает harness-клиента с pcAudio, кликает тумблер
# (вкл/выкл), затем клиент сам шлёт SPEAKER 1/0; проверяет SPEAKER_STATUS/PC_AUDIO по журналу клиента и скриншоты.
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class PcUi {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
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
    System.Threading.Thread.Sleep(90);
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
    System.Threading.Thread.Sleep(70);
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
}
'@
[PcUi]::MakeDpiAware()
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$logFile = Join-Path $OutDir "pc_audio_panel_scenario.log"
Set-Content -Path $logFile -Value "" -Encoding UTF8
$checks = New-Object System.Collections.ArrayList
function Log([string]$m) { $line = "{0:HH:mm:ss.fff} {1}" -f (Get-Date), $m; Write-Host $line; Add-Content -Path $logFile -Value $line -Encoding UTF8 }
function Check([string]$name, [bool]$ok, [string]$details) {
    [void]$checks.Add([pscustomobject]@{ name = $name; passed = $ok; details = $details })
    Log ("{0}  {1}: {2}" -f $(if ($ok) { "PASS" } else { "FAIL" }), $name, $details)
}
function Test-Listening([int]$p) { [bool](& netstat -ano -p tcp | Select-String -Pattern (":{0}\s+.*LISTENING" -f $p)) }
function Get-PanelRect([int]$procId) {
    $h = [PcUi]::Find([uint32]$procId, "MicBridge")
    if ($h -eq [IntPtr]::Zero) { return $null }
    $r = New-Object PcUi+RECT
    [void][PcUi]::GetWindowRect($h, [ref]$r)
    return [pscustomobject]@{ Hwnd = $h; L = $r.L; T = $r.T; W = ($r.R - $r.L); H = ($r.B - $r.T); Scale = (($r.R - $r.L) / 400.0); LogicalH = (($r.B - $r.T) / (($r.R - $r.L) / 400.0)) }
}
function Show-Panel([int]$procId) {
    for ($i = 0; $i -lt 4; $i++) {
        $pr = Get-PanelRect $procId
        if ($pr) { return $pr }
        Start-Process -FilePath $Exe -ArgumentList "--show" -WindowStyle Hidden | Out-Null
        Start-Sleep -Milliseconds 2600
    }
    return $null
}
function Capture-Panel([int]$procId, [string]$file) {
    $pr = Show-Panel $procId
    if (-not $pr) { throw "Panel window not found for $file" }
    Start-Sleep -Milliseconds 250
    $pr = Get-PanelRect $procId
    if (-not $pr) { throw "Panel hidden before capture $file" }
    $bmp = New-Object System.Drawing.Bitmap $pr.W, $pr.H
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $front = ([PcUi]::GetForegroundWindow() -eq $pr.Hwnd)
    if ($front) { $g.CopyFromScreen($pr.L, $pr.T, 0, 0, (New-Object System.Drawing.Size $pr.W, $pr.H)) }
    $g.Dispose()
    if (-not $front) {
        # окно не на переднем плане — дорисовываем содержимое через PrintWindow
        $bmp.Dispose()
        $bmp = New-Object System.Drawing.Bitmap $pr.W, $pr.H
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $hdc = $g.GetHdc()
        $pw = Add-Type -MemberDefinition '[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);' -Name PcPrintWin -Namespace PcUiNative -PassThru -ErrorAction SilentlyContinue
        if ($pw) { [void]$pw::PrintWindow($pr.Hwnd, $hdc, 2) }
        $g.ReleaseHdc($hdc); $g.Dispose()
    }
    $path = Join-Path $OutDir $file
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return $pr
}
function Click-Logical([int]$procId, [double]$x, [double]$y) {
    $pr = Show-Panel $procId
    if (-not $pr) { throw "Panel not visible for click" }
    Start-Sleep -Milliseconds 150
    $pr = Get-PanelRect $procId
    if (-not $pr) { throw "Panel disappeared before click" }
    $px = [int][math]::Round($pr.L + $x * $pr.Scale)
    $py = [int][math]::Round($pr.T + $y * $pr.Scale)
    [PcUi]::Click($px, $py)
    return $pr
}
function Get-ClientLog { if (Test-Path $clientLogPath) { return (Get-Content $clientLogPath -Encoding UTF8 -ErrorAction SilentlyContinue) } else { return @() } }
function Wait-StatusCount([int]$n, [int]$timeoutMs) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
        $lines = @(Get-ClientLog | Where-Object { $_ -match ' STATUS enabled=' })
        if ($lines.Count -ge $n) { return $true }
        Start-Sleep -Milliseconds 60
    }
    return $false
}

$prevDevice = $env:MICBRIDGE_PC_AUDIO_DEVICE
$prevSettings = $env:MICBRIDGE_SETTINGS_DIR
$prevSuffix = $env:MICBRIDGE_INSTANCE_SUFFIX
$app = $null; $client = $null
try {
    if (Test-Listening $Port) { throw "Порт $Port уже занят — освободите его перед сценарием" }
    $env:MICBRIDGE_PC_AUDIO_DEVICE = $Device
    if ($SettingsDir) { $env:MICBRIDGE_SETTINGS_DIR = $SettingsDir } else { Remove-Item Env:\MICBRIDGE_SETTINGS_DIR -ErrorAction SilentlyContinue }
    if ($InstanceSuffix) { $env:MICBRIDGE_INSTANCE_SUFFIX = $InstanceSuffix } else { Remove-Item Env:\MICBRIDGE_INSTANCE_SUFFIX -ErrorAction SilentlyContinue }

    Log ("Запуск приложения: {0}, порт {1}, устройство pcAudio «{2}», suffix='{3}', settings='{4}'" -f $Exe, $Port, $Device, $InstanceSuffix, $SettingsDir)
    $app = Start-Process -FilePath $Exe -ArgumentList '--show' -PassThru -WindowStyle Hidden
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Listening $Port) -and $sw.ElapsedMilliseconds -lt 12000) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Listening $Port)) { throw "Сервер не начал слушать порт $Port" }
    Start-Sleep -Milliseconds 500

    $clientLogPath = Join-Path $OutDir "pc_audio_panel_client.log"
    $clientResult = Join-Path $OutDir "pc_audio_panel_client.json"
    Remove-Item $clientLogPath, $clientResult -ErrorAction SilentlyContinue
    $client = Start-Process -FilePath $Harness -ArgumentList @("--mode", "panelClient", "--host", "127.0.0.1", "--port", "$Port", "--hold", "24", "--send", "12:1,19:0", "--out", $OutDir, "--result", "pc_audio_panel_client.json", "--log", "pc_audio_panel_client.log", "--label", "panel") -PassThru -WindowStyle Hidden
    $t0 = Get-Date
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt 8000) {
        if (@(Get-ClientLog | Where-Object { $_ -match 'HELLO_ACK ok=True' }).Count -ge 1) { break }
        Start-Sleep -Milliseconds 80
    }
    $ackLine = @(Get-ClientLog | Where-Object { $_ -match 'HELLO_ACK' }) | Select-Object -First 1
    Log ("Клиент panelClient запущен: {0}" -f $ackLine)

    # --- панель: исходное состояние (подключён, тумблер выключен) ---
    $pr = Show-Panel $app.Id
    if (-not $pr) { throw "Панель не найдена после --show" }
    Start-Sleep -Milliseconds 1500
    $pr = Capture-Panel $app.Id "pc_audio_panel_off.png"
    Log ("Снимок pc_audio_panel_off.png: окно {0}x{1}, логическая высота {2:F1}" -f $pr.W, $pr.H, $pr.LogicalH)

    # --- клик по тумблеру «Звук на телефон» (вкл) ---
    $toggleX = 341.0
    $toggleY = 230.5
    $okOn = $false
    for ($attempt = 0; $attempt -lt 4 -and -not $okOn; $attempt++) {
        [void](Click-Logical $app.Id $toggleX $toggleY)
        $okOn = Wait-StatusCount 1 2500
        if (-not $okOn) { Start-Sleep -Milliseconds 400 }
    }
    Log ("После клика по тумблеру (вкл): STATUS получен={0}" -f $okOn)
    Start-Sleep -Milliseconds 1200
    [void](Capture-Panel $app.Id "pc_audio_panel_on.png")

    # --- клик по тумблеру (выкл) ---
    $okOff = $false
    for ($attempt = 0; $attempt -lt 4 -and -not $okOff; $attempt++) {
        [void](Click-Logical $app.Id $toggleX $toggleY)
        $okOff = Wait-StatusCount 2 2500
        if (-not $okOff) { Start-Sleep -Milliseconds 400 }
    }
    Log ("После повторного клика по тумблеру (выкл): STATUS получен={0}" -f $okOff)
    Start-Sleep -Milliseconds 1000
    [void](Capture-Panel $app.Id "pc_audio_panel_off2.png")

    # --- телефон сам присылает SPEAKER 1 (T+12) и SPEAKER 0 (T+19); снимок в T+14.5 ---
    $elapsed = ((Get-Date) - $t0).TotalSeconds
    if ($elapsed -lt 14.5) { Start-Sleep -Milliseconds ([int]((14.5 - $elapsed) * 1000)) }
    $prPhone = Capture-Panel $app.Id "pc_audio_panel_phone_on.png"
    Log ("Снимок pc_audio_panel_phone_on.png (включение с телефона): окно {0}x{1}" -f $prPhone.W, $prPhone.H)

    # --- ждём завершения клиента ---
    $client.WaitForExit(30000) | Out-Null
    if (-not $client.HasExited) { try { $client.Kill() } catch { } }

    $data = Get-Content $clientResult -Raw -Encoding UTF8 | ConvertFrom-Json
    $statuses = @($data.statuses)
    Log ("Клиент завершён: статусов={0}, PC_AUDIO всего={1}, PING={2}, aliveAtEnd={3}, closedAfterBye={4}" -f $statuses.Count, $data.pcAudioTotal, $data.pingCount, $data.aliveAtEnd, $data.closedAfterBye)
    foreach ($s in $statuses) { Log ("  STATUS tick={0:F2} enabled={1} error={2} pcAudioCount={3} seq={4}" -f $s.tick, $s.enabled, $s.error, $s.pcAudioCount, $s.seq) }

    $s0 = if ($statuses.Count -ge 1) { $statuses[0] } else { $null }
    $s1 = if ($statuses.Count -ge 2) { $statuses[1] } else { $null }
    $s2 = if ($statuses.Count -ge 3) { $statuses[2] } else { $null }
    $s3 = if ($statuses.Count -ge 4) { $statuses[3] } else { $null }
    Check "panel_toggle_on_status" ($okOn -and $null -ne $s0 -and $s0.enabled -eq $true -and $s0.pcAudioCount -eq 0) ("panel click 1 -> STATUS enabled={0}, pcAudioCount={1}" -f $s0.enabled, $s0.pcAudioCount)
    Check "panel_toggle_starts_pc_audio" ($null -ne $s1 -and $s1.enabled -eq $false -and $s1.pcAudioCount -ge 40) ("panel click 2 -> STATUS enabled={0}, PC_AUDIO before off={1} (ожидается >= 40 за ~1.2+ с)" -f $s1.enabled, $s1.pcAudioCount)
    Check "panel_toggle_stops_pc_audio" ($null -ne $s0 -and $null -ne $s1 -and $s1.pcAudioCount -gt $s0.pcAudioCount) ("PC_AUDIO при включённом тумблере={0}" -f $s1.pcAudioCount)
    Check "phone_speaker_on_status" ($null -ne $s2 -and $s2.enabled -eq $true -and $s2.pcAudioCount -eq $s1.pcAudioCount) ("phone SPEAKER 1 -> STATUS enabled={0}, PC_AUDIO пока выключено={1} (не выросло с {2})" -f $s2.enabled, $s2.pcAudioCount, $s1.pcAudioCount)
    Check "phone_speaker_starts_and_stops_pc_audio" ($null -ne $s3 -and $s3.enabled -eq $false -and ($s3.pcAudioCount - $s2.pcAudioCount) -ge 150 -and ($data.pcAudioTotal - $s3.pcAudioCount) -eq 0) ("phone SPEAKER 0 -> STATUS enabled={0}; PC_AUDIO за время phone-on={1} (ожидается >=150); после последнего STATUS false={2}" -f $s3.enabled, ($s3.pcAudioCount - $s2.pcAudioCount), ($data.pcAudioTotal - $s3.pcAudioCount))
    Check "panel_client_alive_and_bye" ($data.aliveAtEnd -eq $true -and $data.closedAfterBye -eq $true -and $data.pingCount -ge 8) ("aliveAtEnd={0}, closedAfterBye={1}, PING={2} (ожидается ~12 за 24 с)" -f $data.aliveAtEnd, $data.closedAfterBye, $data.pingCount)

    # --- корректный выход: кнопка «Выход» в панели ---
    $prExit = Show-Panel $app.Id
    if ($prExit) {
        [void](Click-Logical $app.Id 200 ($prExit.LogicalH - 37))
        Start-Sleep -Milliseconds 1500
    }
    $appAlive = [bool](Get-Process -Id $app.Id -ErrorAction SilentlyContinue)
    if ($appAlive) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 700 }
    $portFree = -not (Test-Listening $Port)
    Check "panel_app_exit_and_port_free" ((-not [bool](Get-Process -Id $app.Id -ErrorAction SilentlyContinue)) -and $portFree) ("процесс завершён={0}, порт {1} свободен={2}" -f (-not [bool](Get-Process -Id $app.Id -ErrorAction SilentlyContinue)), $Port, $portFree)
}
catch {
    Log ("ИСКЛЮЧЕНИЕ: " + $_.Exception.Message + " @ " + $_.InvocationInfo.PositionMessage)
    [void]$checks.Add([pscustomobject]@{ name = "exception"; passed = $false; details = $_.Exception.Message })
    if ($client -and -not $client.HasExited) { try { $client.Kill() } catch { } }
    if ($app -and -not $app.HasExited) { try { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue } catch { } }
}
finally {
    if ($null -eq $prevDevice) { Remove-Item Env:\MICBRIDGE_PC_AUDIO_DEVICE -ErrorAction SilentlyContinue } else { $env:MICBRIDGE_PC_AUDIO_DEVICE = $prevDevice }
    if ($null -eq $prevSettings) { Remove-Item Env:\MICBRIDGE_SETTINGS_DIR -ErrorAction SilentlyContinue } else { $env:MICBRIDGE_SETTINGS_DIR = $prevSettings }
    if ($null -eq $prevSuffix) { Remove-Item Env:\MICBRIDGE_INSTANCE_SUFFIX -ErrorAction SilentlyContinue } else { $env:MICBRIDGE_INSTANCE_SUFFIX = $prevSuffix }
    $failed = @($checks | Where-Object { -not $_.passed })
    Log ("=== ИТОГ: проверок {0}, не пройдено {1} ===" -f $checks.Count, $failed.Count)
    $checks | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir "pc_audio_panel_result.json") -Encoding UTF8
}
