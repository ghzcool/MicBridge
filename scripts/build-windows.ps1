param(
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipPublish,
    [string]$OutDir = ""
)
# Сборка Windows-приложения MicBridge: unit-тесты + публикация self-contained single-file win-x64 в dist\windows\MicBridge.exe.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Get-Dotnet8 {
    $candidates = @()
    if ($env:DOTNET8_DOTNET) { $candidates += $env:DOTNET8_DOTNET }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    $candidates += (Join-Path $env:ProgramFiles "dotnet\dotnet.exe")
    # портативный .NET 8 SDK, найденный в окружении этого ПК (в PATH по умолчанию только SDK 6)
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
    throw "Не найден .NET SDK 8. Установите .NET 8 SDK или задайте переменную окружения DOTNET8_DOTNET с путём к dotnet.exe."
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$dotnet = Get-Dotnet8
Write-Host "Используется .NET SDK 8: $dotnet"

$appProject = Join-Path $root "windows\MicBridge.Windows\MicBridge.Windows.csproj"
$testProject = Join-Path $root "windows\MicBridge.Tests\MicBridge.Tests.csproj"
if ($OutDir) {
    $outDir = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
} else {
    $outDir = Join-Path $root "dist\windows"
}

if (-not $SkipTests) {
    Write-Host "--- Unit-тесты ---"
    & $dotnet test $testProject -c $Configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw "Unit-тесты завершились с ошибкой (код $LASTEXITCODE)" }
}

if (-not $SkipPublish) {
    if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
    Write-Host "--- Публикация self-contained single-file win-x64 ---"
    & $dotnet publish $appProject -c $Configuration -r win-x64 --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        --nologo `
        -o $outDir
    if ($LASTEXITCODE -ne 0) { throw "Публикация завершилась с ошибкой (код $LASTEXITCODE)" }

    $exe = Join-Path $outDir "MicBridge.exe"
    if (-not (Test-Path $exe)) { throw "Не найден результат публикации: $exe" }
    $item = Get-Item $exe
    Write-Host ("Готово: {0} ({1:N1} МБ)" -f $item.FullName, ($item.Length / 1MB))
}
