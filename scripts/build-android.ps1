param(
    [switch]$WithTests
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$androidDir = Join-Path $root 'android'
$gradle = 'C:\Android\gradle-8.9\bin\gradle.bat'
$apkSource = Join-Path $androidDir 'app\build\outputs\apk\debug\app-debug.apk'
$distDir = Join-Path $root 'dist\android'
$apkTarget = Join-Path $distDir 'MicBridge.apk'
$verifyScript = Join-Path $PSScriptRoot 'verify-android-localization.ps1'

if (-not (Test-Path $gradle)) { throw "Gradle не найден: $gradle" }
if (-not (Test-Path 'C:\Android\jdk21')) { throw 'JDK 21 не найден: C:\Android\jdk21' }
if (-not (Test-Path 'C:\Android\Sdk')) { throw 'Android SDK не найден: C:\Android\Sdk' }

$env:JAVA_HOME = 'C:\Android\jdk21'
$env:ANDROID_HOME = 'C:\Android\Sdk'
$env:ANDROID_SDK_ROOT = 'C:\Android\Sdk'

Push-Location $root
try {
    if (Test-Path $verifyScript) {
        & $verifyScript
        if ($LASTEXITCODE -ne 0) { throw "Android localization verification failed (exit code $LASTEXITCODE)" }
    }
    if ($WithTests) {
        & $gradle -p $androidDir testDebugUnitTest --no-daemon
        if ($LASTEXITCODE -ne 0) { throw "Unit-тесты Android завершились с ошибкой (код $LASTEXITCODE)" }
    }

    & $gradle -p $androidDir assembleDebug --no-daemon
    if ($LASTEXITCODE -ne 0) { throw "Сборка Android завершилась с ошибкой (код $LASTEXITCODE)" }

    if (-not (Test-Path $apkSource)) { throw "APK не найден после сборки: $apkSource" }

    New-Item -ItemType Directory -Force -Path $distDir | Out-Null
    Copy-Item -Path $apkSource -Destination $apkTarget -Force
    $size = (Get-Item $apkTarget).Length
    Write-Host "APK built: $apkTarget ($size bytes)"
} finally {
    Pop-Location
}
