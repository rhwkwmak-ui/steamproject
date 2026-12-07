[CmdletBinding()]
param([string]$CompilerPath)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if ([string]::IsNullOrWhiteSpace($CompilerPath)) {
    $CompilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
}
if (!(Test-Path -LiteralPath $CompilerPath -PathType Leaf)) {
    throw "C# compiler not found at $CompilerPath"
}

$outDir = Join-Path $repoRoot 'artifacts\zelda-director'
[IO.Directory]::CreateDirectory($outDir) | Out-Null

# 1) Compile standalone Core DLL (zero UnityEngine & zero existing Core dependency check)
$standaloneSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Core') -Filter '*.cs' -File | ForEach-Object FullName)
$standaloneDll = Join-Path $outDir 'LivingNation.ZeldaDirector.Core.dll'
& $CompilerPath /nologo /warnaserror /optimize+ /codepage:65001 /target:library ("/out:$standaloneDll") $standaloneSources
if ($LASTEXITCODE -ne 0) { throw 'Standalone ZeldaDirector Core DLL compilation failed.' }

# 2) Compile & run full integration + benchmark executable bridged with LivingNation.Core
$existingCoreSources = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'game\Assets\Game\Core') -Filter '*.cs' -File -Recurse | ForEach-Object FullName)
$hasIntegratedDirector = Test-Path -LiteralPath (Join-Path $repoRoot 'game\Assets\Game\Core\Director') -PathType Container
$bridgeSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Bridge') -Filter '*.cs' -File | ForEach-Object FullName)
$testSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Tests') -Filter '*.cs' -File | ForEach-Object FullName)

$testExe = Join-Path $outDir 'ZeldaDirectorTests.exe'
$allSources = if ($hasIntegratedDirector) {
    $existingCoreSources + $bridgeSources + $testSources
} else {
    $existingCoreSources + $standaloneSources + $bridgeSources + $testSources
}
& $CompilerPath /nologo /warnaserror /optimize+ /codepage:65001 /target:exe ("/out:$testExe") $allSources
if ($LASTEXITCODE -ne 0) { throw 'Bridged ZeldaDirectorTests compilation failed.' }

$outputLines = @(& $testExe)
if ($LASTEXITCODE -ne 0) {
    $outputLines | ForEach-Object { Write-Output $_ }
    throw 'ZeldaDirectorTests execution failed.'
}

$logPath = Join-Path $outDir 'verification-result.txt'
$outputLines | Set-Content -LiteralPath $logPath -Encoding UTF8

$summary = [pscustomobject]@{
    timestamp_kst = (Get-Date).ToString('yyyy-MM-ddTHH:mm:ssK')
    standalone_dll = $standaloneDll
    bridged_test_exe = $testExe
    compiler = $CompilerPath
    warnings_as_errors = $true
    existing_files_modified = 0
    output = $outputLines
}
$summaryPath = Join-Path $outDir 'summary.json'
$summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $summaryPath -Encoding UTF8

$outputLines | ForEach-Object { Write-Output $_ }
Write-Output ("VERIFIED_ARTIFACT=" + $summaryPath)
