param(
    [string]$ResDir,
    [string]$SourceDir
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
if (-not $ResDir) { $ResDir = Join-Path $root 'android\app\src\main\res' }
if (-not $SourceDir) { $SourceDir = Join-Path $root 'android\app\src\main\java' }

function Read-Strings([string]$path) {
    if (-not (Test-Path $path)) { throw "Strings file not found: $path" }
    $doc = New-Object System.Xml.XmlDocument
    $doc.LoadXml((Get-Content -Raw -Encoding UTF8 $path))
    $map = [ordered]@{}
    $dups = @()
    foreach ($node in $doc.DocumentElement.ChildNodes) {
        if ($node.NodeType -ne 'Element') { continue }
        if ($node.LocalName -ne 'string') { continue }
        $name = $node.GetAttribute('name')
        if (-not $name) { throw "Empty resource name in $path" }
        if ($map.Contains($name)) { $dups += $name } else { $map[$name] = $node.InnerText }
    }
    if ($dups.Count -gt 0) { throw "Duplicate keys in ${path}: $($dups -join ', ')" }
    return $map
}

function Get-Placeholders([string]$value) {
    return @([regex]::Matches($value, '%\d+\$[sd]') | ForEach-Object { $_.Value } | Sort-Object -Unique)
}

function Fail([string]$message) {
    Write-Host "ERROR: $message"
    exit 1
}

if (-not (Test-Path $ResDir)) { Fail "Resources directory not found: $ResDir" }
if (-not (Test-Path $SourceDir)) { Fail "Source directory not found: $SourceDir" }

$cyrillic = '[\u0400-\u04FF]'
$locales = [ordered]@{
    'values-ru' = 'ru'
    'values-es' = 'es'
    'values-pt' = 'pt'
    'values-de' = 'de'
    'values-fr' = 'fr'
    'values-it' = 'it'
    'values-tr' = 'tr'
    'values-zh' = 'zh'
    'values-ja' = 'ja'
    'values-ko' = 'ko'
    'values-hi' = 'hi'
    'values-id' = 'id'
    'values-b+zh+Hant' = 'zh-Hant (English fallback)'
}

$basePath = Join-Path $ResDir 'values\strings.xml'
$base = Read-Strings $basePath
if ($base.Count -eq 0) { Fail "Base strings file is empty: $basePath" }
if (-not $base.Contains('app_name')) { Fail "Base strings file has no app_name key" }

foreach ($key in $base.Keys) {
    if ([string]::IsNullOrWhiteSpace($base[$key])) { Fail "Empty value in values/strings.xml: $key" }
    if ($base[$key] -match $cyrillic) { Fail "Base English resource contains Cyrillic: $key" }
}

Write-Host "=== Android localization verification ==="
Write-Host ("values (en, base/fallback): {0} keys" -f $base.Count)

foreach ($folder in $locales.Keys) {
    $path = Join-Path $ResDir (Join-Path $folder 'strings.xml')
    $data = Read-Strings $path
    $missing = @($base.Keys | Where-Object { -not $data.Contains($_) })
    $extra = @($data.Keys | Where-Object { -not $base.Contains($_) })
    if ($missing.Count -gt 0) { Fail ("{0}: missing keys: {1}" -f $folder, ($missing -join ', ')) }
    if ($extra.Count -gt 0) { Fail ("{0}: extra keys: {1}" -f $folder, ($extra -join ', ')) }

    foreach ($key in $base.Keys) {
        $value = $data[$key]
        if ([string]::IsNullOrWhiteSpace($value)) { Fail ("{0}: empty value for key {1}" -f $folder, $key) }
        if ($folder -ne 'values-ru' -and $value -match $cyrillic) {
            Fail ("{0}: Cyrillic text in non-Russian translation of {1}" -f $folder, $key)
        }
        $basePh = (Get-Placeholders $base[$key]) -join ','
        $trPh = (Get-Placeholders $value) -join ','
        if ($basePh -ne $trPh) {
            Fail ("{0}: placeholder mismatch for {1}: base=[{2}] translation=[{3}]" -f $folder, $key, $basePh, $trPh)
        }
        if ($folder -eq 'values-b+zh+Hant' -and $value -ne $base[$key]) {
            Fail ("{0}: zh-Hant fallback must match the English base key {1}" -f $folder, $key)
        }
    }
    Write-Host ("{0} ({1}): {2} keys OK" -f $folder, $locales[$folder], $data.Count)
}

$sourceFiles = @(Get-ChildItem -Path $SourceDir -Recurse -Filter *.kt -File)
if ($sourceFiles.Count -eq 0) { Fail "No .kt files found in $SourceDir" }
$referenced = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($file in $sourceFiles) {
    $text = Get-Content -Raw -Encoding UTF8 $file.FullName
    if ($text -match $cyrillic) { Fail ("Cyrillic text in main Kotlin source (strings must live in resources): {0}" -f $file.FullName) }
    foreach ($m in [regex]::Matches($text, 'R\.string\.([A-Za-z0-9_]+)')) {
        [void]$referenced.Add($m.Groups[1].Value)
    }
}
$unknownRefs = @($referenced | Where-Object { -not $base.Contains($_) } | Sort-Object)
if ($unknownRefs.Count -gt 0) {
    Fail ("Kotlin sources reference missing R.string keys: {0}" -f ($unknownRefs -join ', '))
}
$unused = @($base.Keys | Where-Object { -not $referenced.Contains($_) } | Sort-Object)
if ($unused.Count -gt 0) {
    Fail ("Unused string resources: {0}" -f ($unused -join ', '))
}

Write-Host ("Sources: {0} .kt files, no Cyrillic, {1} R.string references resolved, unused keys: 0" -f $sourceFiles.Count, $referenced.Count)
Write-Host ("RESULT: OK - en (base) + {0} translations + zh-Hant fallback, {1} keys per file" -f ($locales.Count - 1), $base.Count)
exit 0
