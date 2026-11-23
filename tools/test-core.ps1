[CmdletBinding()]
param([string]$CompilerPath)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if([string]::IsNullOrWhiteSpace($CompilerPath)){
    $CompilerPath=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
}
if(!(Test-Path -LiteralPath $CompilerPath -PathType Leaf)){throw 'C# compiler not found. Supply -CompilerPath.'}
$outputRoot=Join-Path $taskRoot 'artifacts\core-tests'
[IO.Directory]::CreateDirectory($outputRoot)|Out-Null
$assembly=Join-Path $outputRoot 'PlacementTests.exe'
$sources=@(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'game\Assets\Game\Core') -Filter '*.cs' -File -Recurse|ForEach-Object FullName)
$sources+=Join-Path $taskRoot 'tests\Core\PlacementTests.cs'
& $CompilerPath /nologo /warnaserror /codepage:65001 /target:exe ('/out:'+$assembly) $sources
if($LASTEXITCODE -ne 0){throw 'Core compilation failed.'}
& $assembly
if($LASTEXITCODE -ne 0){throw 'Core tests failed.'}
Write-Output 'Core only: run Unity integration and human gameplay checks separately; see docs/19_현재상태.md.'