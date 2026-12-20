param(
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipPublish,
    [string]$OutDir = ""
)
# Сборка media source виртуальной камеры MicBridge: AOT-публикация win-x64 (self-contained DLL)
# в dist\vcam\MicBridge.VCam.Source.dll + smoke/unit-тесты через vcam\MicBridge.VCam.AotTest.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Get-Dotnet10 {
    $homeDotnet = Join-Path $env:USERPROFILE "dotnet10\dotnet.exe"
    $tempDotnet = Join-Path $env:USERPROFILE "AppData\Local\Temp\opencode\vcam-research\dotnet10\dotnet.exe"
    $candidates = @()
    if ($env:DOTNET10_DOTNET) { $candidates += $env:DOTNET10_DOTNET }
    $candidates += $homeDotnet
    $candidates += $tempDotnet

    foreach ($exe in ($candidates | Where-Object { $_ } | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $exe)) { continue }
        try {
            $sdks = & $exe --list-sdks 2>$null
            if ($LASTEXITCODE -eq 0 -and ($sdks | Select-String -Pattern '^10\.' -Quiet)) {
                return $exe
            }
        } catch { }
    }

    # Стабильное размещение SDK 10 в профиле: копируем из temp-пути, если его там ещё нет.
    if ((Test-Path -LiteralPath $tempDotnet) -and -not (Test-Path -LiteralPath $homeDotnet)) {
        $tempDir = Split-Path -Parent $tempDotnet
        $homeDir = Split-Path -Parent $homeDotnet
        Write-Host "Копирование .NET 10 SDK в $homeDir ..."
        Copy-Item -LiteralPath $tempDir -Destination $homeDir -Recurse -Force
        if (Test-Path -LiteralPath $homeDotnet) { return $homeDotnet }
    }

    throw "Не найден .NET SDK 10. Задайте DOTNET10_DOTNET или установите SDK 10 в %USERPROFILE%\dotnet10."
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$dotnet = Get-Dotnet10
$dotnetDir = Split-Path -Parent $dotnet
Write-Host "Используется .NET SDK 10: $dotnet"

$artifactsDir = Join-Path $root "artifacts\vcam"
if (-not (Test-Path $artifactsDir)) { New-Item -ItemType Directory -Force -Path $artifactsDir | Out-Null }
$publishDir = Join-Path $artifactsDir "publish"

$sourceProject = Join-Path $root "vcam\MicBridge.VCam.Source\MicBridge.VCam.Source.csproj"
$testProject = Join-Path $root "vcam\MicBridge.VCam.AotTest\MicBridge.VCam.AotTest.csproj"

if ($OutDir) {
    $outDir = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
} else {
    $outDir = Join-Path $root "dist\vcam"
}
$outDll = Join-Path $outDir "MicBridge.VCam.Source.dll"

if (-not $SkipPublish) {
    if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
    $publishLog = Join-Path $artifactsDir "publish.log"
    Write-Host "--- AOT-публикация win-x64 ---"
    & $dotnet publish $sourceProject -c $Configuration -r win-x64 -p:Platform=x64 --nologo -o $publishDir 2>&1 |
        Tee-Object -FilePath $publishLog
    if ($LASTEXITCODE -ne 0) { throw "Публикация завершилась с ошибкой (код $LASTEXITCODE)" }

    $publishedDll = Join-Path $publishDir "MicBridge.VCam.Source.dll"
    if (-not (Test-Path $publishedDll)) { throw "Не найден результат публикации: $publishedDll" }
    if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
    Copy-Item -LiteralPath $publishedDll -Destination $outDll -Force
    # Оставляем в artifacts только логи/проверки; промежуточный publish (с PDB) не храним.
    Remove-Item -Recurse -Force $publishDir
}

if (-not (Test-Path $outDll)) { throw "Не найден DLL для проверки/тестов: $outDll" }
$dllItem = Get-Item -LiteralPath $outDll
$sha256 = (Get-FileHash -LiteralPath $outDll -Algorithm SHA256).Hash.ToUpperInvariant()
Write-Host ("DLL: {0} ({1:N0} байт, {2:N2} МБ)" -f $dllItem.FullName, $dllItem.Length, ($dllItem.Length / 1MB))
Write-Host "SHA-256: $sha256"

# Проверка отсутствия абсолютных путей к профилю/temp и список импортируемых DLL.
$bytes = [IO.File]::ReadAllBytes($outDll)
$ascii = [Text.Encoding]::ASCII.GetString($bytes)
$unicode = [Text.Encoding]::Unicode.GetString($bytes)
$forbidden = @("C:\Users", "Users\Family", "AppData\Local\Temp", "Temp\opencode", "dotnet10")
$pathHits = @()
foreach ($p in $forbidden) {
    $count = ([regex]::Matches($ascii, [regex]::Escape($p))).Count + ([regex]::Matches($unicode, [regex]::Escape($p))).Count
    if ($count -gt 0) { $pathHits += "$p=$count" }
}
$absolutePathMatches = [regex]::Matches($ascii, '[A-Za-z]:\\[A-Za-z0-9_ .\\-]{3,120}') |
    ForEach-Object { $_.Value } | Sort-Object -Unique

$dumpbin = Get-Command dumpbin -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
if (-not $dumpbin) {
    $dumpbin = Get-ChildItem "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Tools\MSVC\*\bin\Hostx64\x64\dumpbin.exe" -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
$depsLog = Join-Path $artifactsDir "dll-check.txt"
$checkLines = @()
$checkLines += "DLL: $($dllItem.FullName)"
$checkLines += "Size: $($dllItem.Length)"
$checkLines += "SHA256: $sha256"
$checkLines += ("ForbiddenPathHits: " + $(if ($pathHits.Count -eq 0) { "none" } else { $pathHits -join ", " }))
$checkLines += ("AbsolutePathsInDll: " + $(if ($absolutePathMatches) { $absolutePathMatches -join "; " } else { "none" }))
if ($dumpbin) {
    $checkLines += "--- dumpbin /dependents ---"
    $checkLines += (& $dumpbin /nologo /dependents $outDll 2>&1 | Out-String)
} else {
    $checkLines += "dumpbin not found"
}
$checkLines | Set-Content -LiteralPath $depsLog -Encoding UTF8
if ($pathHits.Count -gt 0) { throw "В DLL найдены недопустимые абсолютные пути: $($pathHits -join ', ')" }
Write-Host "Проверка DLL: OK ($depsLog)"

$testSummary = "skipped"
if (-not $SkipTests) {
    $testBuildLog = Join-Path $artifactsDir "test-build.log"
    Write-Host "--- Сборка тестового проекта ---"
    & $dotnet build $testProject -c $Configuration -p:Platform=x64 --nologo 2>&1 |
        Tee-Object -FilePath $testBuildLog
    if ($LASTEXITCODE -ne 0) { throw "Сборка тестов завершилась с ошибкой (код $LASTEXITCODE)" }

    $testExe = Join-Path $root "vcam\MicBridge.VCam.AotTest\bin\x64\$Configuration\net10.0-windows10.0.22621.0\MicBridge.VCam.AotTest.exe"
    if (-not (Test-Path $testExe)) { throw "Не найден исполняемый файл тестов: $testExe" }

    $env:DOTNET_ROOT = $dotnetDir
    $env:DOTNET_ROOT_X64 = $dotnetDir
    $testSummary = @()
    foreach ($format in @("rgb32", "nv12")) {
        $testLog = Join-Path $artifactsDir "test-$format.log"
        Write-Host "--- Тесты: $format ---"
        & $testExe $outDll $format 2>&1 | Tee-Object -FilePath $testLog
        if ($LASTEXITCODE -ne 0) { throw "Тесты ($format) завершились с ошибкой (код $LASTEXITCODE)" }
        $testSummary += "$format=PASS"
    }
    $testSummary = $testSummary -join ", "
}

$shaLog = Join-Path $artifactsDir "sha256.txt"
"$sha256  MicBridge.VCam.Source.dll ($($dllItem.Length) bytes)" | Set-Content -LiteralPath $shaLog -Encoding ASCII
$summaryLog = Join-Path $artifactsDir "build-summary.txt"
@(
    "DLL: $outDll",
    "Size: $($dllItem.Length)",
    "SHA256: $sha256",
    "Tests: $testSummary",
    "Dotnet10: $dotnet"
) | Set-Content -LiteralPath $summaryLog -Encoding UTF8

Write-Host "Готово: $outDll"
Write-Host "Тесты: $testSummary"
