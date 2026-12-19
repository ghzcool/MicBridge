param(
    [string[]]$Langs = @('en','ru','es','pt','de','fr','it','tr','zh','ja','ko','hi','id'),
    [string]$Exe = 'C:\fun\btmic\dist\windows\MicBridge.exe',
    [string]$OutDir = 'C:\fun\btmic\artifacts\windows'
)
# Снимает панель MicBridge в каждом языке через MICBRIDGE_LANG (запуск --show, снимок, корректный выход).
$ErrorActionPreference = 'Stop'
$logPath = Join-Path $OutDir 'loc_screenshots.log'
Set-Content -Path $logPath -Value '' -Encoding UTF8
function Log([string]$m) { $line = '{0:HH:mm:ss.fff} {1}' -f (Get-Date), $m; Write-Host $line; Add-Content -Path $logPath -Value $line -Encoding UTF8 }
function Is-Listening47800 { [bool](& netstat -ano -p tcp | Select-String -Pattern ':47800\s+.*LISTENING') }

$prevLang = $env:MICBRIDGE_LANG
$results = @()
$p = $null
try {
    foreach ($lang in $Langs) {
        Start-Sleep -Milliseconds 400

        $env:MICBRIDGE_LANG = $lang
        $p = Start-Process -FilePath $Exe -PassThru -WindowStyle Hidden
        $ready = $false
        for ($i = 0; $i -lt 40 -and -not $ready; $i++) {
            Start-Sleep -Milliseconds 250
            $ready = Is-Listening47800
        }
        $outFile = Join-Path $OutDir ("loc_{0}.png" -f $lang)
        $exists = $false
        for ($attempt = 0; $attempt -lt 4 -and -not $exists; $attempt++) {
            Remove-Item $outFile -Force -ErrorAction SilentlyContinue
            try {
                & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $OutDir 'capture_panel.ps1') -OutFile $outFile -ProcessId $p.Id -ShowExe $Exe -ShowFirst 2>$null | Out-Null
            } catch { }
            Start-Sleep -Milliseconds 300
            $exists = Test-Path $outFile
            if (-not $exists) { Start-Sleep -Milliseconds 600 }
        }
        $size = if ($exists) { (Get-Item $outFile).Length } else { 0 }

        # корректное закрытие через кнопку «Выход»
        try {
            & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $OutDir 'ui_exit.ps1') -Exe $Exe 2>$null | Out-Null
        } catch { }
        Start-Sleep -Milliseconds 600
        $alive = [bool](Get-Process -Id $p.Id -ErrorAction SilentlyContinue)
        if ($alive) {
            try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { }
            Start-Sleep -Milliseconds 500
        }
        $p = $null
        $portFree = -not (Is-Listening47800)
        Log ("{0}: listening_ready={1}, screenshot={2} ({3} bytes), graceful_close={4}, port_free={5}" -f $lang, $ready, $exists, $size, (-not $alive), $portFree)
        $results += [pscustomobject]@{ lang = $lang; ready = $ready; screenshot = $exists; bytes = $size; closedGracefully = (-not $alive); portFree = $portFree }
    }
}
finally {
    if ($p -and -not $p.HasExited) { try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { } }
    if ($null -eq $prevLang) { Remove-Item Env:\MICBRIDGE_LANG -ErrorAction SilentlyContinue } else { $env:MICBRIDGE_LANG = $prevLang }
    $results | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $OutDir 'loc_screenshots.json') -Encoding UTF8
    $failed = @($results | Where-Object { -not ($_.ready -and $_.screenshot -and $_.closedGracefully -and $_.portFree) })
    Log ("=== ИТОГ: языков {0}, проблемных {1} ===" -f $results.Count, $failed.Count)
}
