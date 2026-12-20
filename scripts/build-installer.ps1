param(
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipPublish
)

# Build the MicBridge virtual microphone + virtual camera installer (MicBridge.Setup.exe):
# unit tests + self-contained single-file win-x64 publish.
# The published exe is copied to dist\windows\MicBridge.Setup.exe without touching MicBridge.exe.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$vcamDllSha256 = "536C0B8B495A5A349F32CD09F3EC9FE26DA2F8F8BBCC65A3248A19CE636FEE89"

function Get-Dotnet8 {
    $candidates = @()
    if ($env:DOTNET8_DOTNET) { $candidates += $env:DOTNET8_DOTNET }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    $candidates += (Join-Path $env:ProgramFiles "dotnet\dotnet.exe")
    # Full .NET 8 SDK kept in the user profile (PATH may only contain SDK 6)
    $candidates += (Join-Path $env:USERPROFILE "Solasta2RU\tools\dotnet8\dotnet.exe")

    foreach ($exe in ($candidates | Where-Object { $_ } | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $exe)) { continue }
        try {
            $sdks = & $exe --list-sdks 2>$null
            if ($LASTEXITCODE -eq 0 -and ($sdks | Select-String -Pattern '^8\.' -Quiet)) {
                return $exe
            }
        } catch { }
    }
    throw ".NET SDK 8 not found. Install .NET 8 SDK or set DOTNET8_DOTNET to dotnet.exe."
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$dotnet = Get-Dotnet8
Write-Host "Using .NET SDK 8: $dotnet"

$appProject = Join-Path $root "installer\MicBridge.Setup\MicBridge.Setup.csproj"
$testProject = Join-Path $root "installer\MicBridge.Setup.Tests\MicBridge.Setup.Tests.csproj"
$artifactsDir = Join-Path $root "artifacts\installer"
$publishDir = Join-Path $artifactsDir "publish"
$distDir = Join-Path $root "dist\windows"
$distExe = Join-Path $distDir "MicBridge.Setup.exe"

$vcamDll = Join-Path $root "dist\vcam\MicBridge.VCam.Source.dll"
if (-not (Test-Path -LiteralPath $vcamDll)) {
    throw "dist\vcam\MicBridge.VCam.Source.dll not found. Run scripts\build-vcam.ps1 first to build the virtual camera media source."
}
$vcamHash = (Get-FileHash -LiteralPath $vcamDll -Algorithm SHA256).Hash
if ($vcamHash -ne $vcamDllSha256) {
    throw "Unexpected SHA-256 for dist\vcam\MicBridge.VCam.Source.dll: got $vcamHash, expected $vcamDllSha256. Rebuild it with scripts\build-vcam.ps1."
}
$resourcesDir = Join-Path $root "installer\MicBridge.Setup\Resources"
if (-not (Test-Path $resourcesDir)) { New-Item -ItemType Directory -Force -Path $resourcesDir | Out-Null }
Copy-Item -LiteralPath $vcamDll -Destination (Join-Path $resourcesDir "MicBridge.VCam.Source.dll") -Force
$resourcesHash = (Get-FileHash -LiteralPath (Join-Path $resourcesDir "MicBridge.VCam.Source.dll") -Algorithm SHA256).Hash
if ($resourcesHash -ne $vcamDllSha256) {
    throw "Copied virtual camera DLL SHA-256 mismatch: got $resourcesHash, expected $vcamDllSha256"
}

if (-not (Test-Path $artifactsDir)) { New-Item -ItemType Directory -Force -Path $artifactsDir | Out-Null }

if (-not $SkipTests) {
    Write-Host "--- Unit tests ---"
    $testLog = Join-Path $artifactsDir "unit_tests_output.txt"
    & $dotnet test $testProject -c $Configuration --nologo 2>&1 | Tee-Object -FilePath $testLog
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed (exit $LASTEXITCODE)" }
}

if (-not $SkipPublish) {
    if (Test-Path $publishDir) {
        Get-ChildItem -LiteralPath $publishDir -Force | Remove-Item -Recurse -Force
    } else {
        New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
    }

    Write-Host "--- Publish self-contained single-file win-x64 ---"
    & $dotnet publish $appProject -c $Configuration -r win-x64 --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        --nologo `
        -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "Publish failed (exit $LASTEXITCODE)" }

    $publishedExe = Join-Path $publishDir "MicBridge.Setup.exe"
    if (-not (Test-Path -LiteralPath $publishedExe)) {
        throw "Published exe not found: $publishedExe"
    }

    $versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($publishedExe)
    if ($versionInfo.FileVersion -notlike "2.0.0*") {
        throw "Unexpected FileVersion: $($versionInfo.FileVersion)"
    }

    $bytes = [System.IO.File]::ReadAllBytes($publishedExe)
    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    if ($text.IndexOf('level="requireAdministrator"', [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw "Published exe manifest does not contain requireAdministrator"
    }
    if ($text.IndexOf('PerMonitorV2', [System.StringComparison]::Ordinal) -lt 0) {
        throw "Published exe manifest does not contain PerMonitorV2 DPI awareness"
    }
    if ($text.IndexOf('8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a', [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw "Published exe manifest does not contain supportedOS"
    }

    if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Force -Path $distDir | Out-Null }
    Copy-Item -LiteralPath $publishedExe -Destination $distExe -Force

    $item = Get-Item -LiteralPath $distExe
    $hash = (Get-FileHash -LiteralPath $distExe -Algorithm SHA256).Hash
    Write-Host ("Installer: {0} ({1} bytes)" -f $item.FullName, $item.Length)
    Write-Host ("SHA-256: {0}" -f $hash)
    Write-Host ("FileVersion: {0}; ProductVersion: {1}" -f $versionInfo.FileVersion, $versionInfo.ProductVersion)

    $infoPath = Join-Path $artifactsDir "build_info.txt"
    @(
        "exe=$($item.FullName)",
        "size=$($item.Length)",
        "sha256=$hash",
        "fileVersion=$($versionInfo.FileVersion)",
        "productVersion=$($versionInfo.ProductVersion)",
        "manifest_requireAdministrator=true",
        "manifest_dpi=PerMonitorV2",
        "manifest_supportedOS=8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a",
        "vcamDllSha256=$vcamDllSha256"
    ) | Set-Content -LiteralPath $infoPath -Encoding UTF8
}
