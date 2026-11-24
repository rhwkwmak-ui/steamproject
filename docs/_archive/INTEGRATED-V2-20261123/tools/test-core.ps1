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
$coreSources=@(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'game\Assets\Game\Core') -Filter '*.cs' -File -Recurse|ForEach-Object FullName)

# Each test program has its own Main, so each is compiled into a separate executable
# together with every Core source file (engine-independent, C# 5, warnings as errors).
$suites=@(
    @{ Name='PlacementTests'; Source='tests\Core\PlacementTests.cs' },
    @{ Name='SimulationTests'; Source='tests\Core\SimulationTests.cs' }
)
foreach($suite in $suites){
    $assembly=Join-Path $outputRoot ($suite.Name+'.exe')
    $sources=$coreSources+@(Join-Path $taskRoot $suite.Source)
    & $CompilerPath /nologo /warnaserror /codepage:65001 /target:exe ('/out:'+$assembly) $sources
    if($LASTEXITCODE -ne 0){throw ($suite.Name+': Core compilation failed.')}
    & $assembly
    if($LASTEXITCODE -ne 0){throw ($suite.Name+': Core tests failed.')}
}
Write-Output 'Core only: run Unity integration and human gameplay checks separately; see docs/19_현재상태.md.'
