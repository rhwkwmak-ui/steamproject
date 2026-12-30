[CmdletBinding()]
param([string]$CompilerPath,[switch]$Benchmark)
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
    @{ Name='PlacementTests'; Source=@('tests\Core\PlacementTests.cs') },
    @{ Name='SimulationTests'; Source=@('tests\Core\SimulationTests.cs') },
    @{ Name='WorldTests'; Source=@('tests\Core\WorldTests.cs','tests\Core\DiplomacyFixture.cs') },
    @{ Name='ControlTests'; Source=@('tests\Core\ControlTests.cs') },
    @{ Name='CourtTests'; Source=@('tests\Core\CourtTests.cs','tests\Core\DiplomacyFixture.cs') },
    @{ Name='DiplomacyTests'; Source=@('tests\Core\DiplomacyTests.cs','tests\Core\DiplomacyFixture.cs') },
    @{ Name='DirectorCoreTests'; Source=@('tests\Core\DirectorCoreTests.cs','tests\Core\DiplomacyFixture.cs') },
    @{ Name='LivingWorldTests'; Source=@('tests\Core\LivingWorldTests.cs','tests\Core\DiplomacyFixture.cs') },
    @{ Name='FirstRaidTests'; Source=@('tests\Core\FirstRaidTests.cs','tests\Core\RealMapFixture.cs','game\Assets\Game\Presentation\GameDataLoader.cs'); Arguments=@((Join-Path $taskRoot 'game\Assets\Game\Resources')) }
)
foreach($suite in $suites){
    $assembly=Join-Path $outputRoot ($suite.Name+'.exe')
    $sources=$coreSources+@($suite.Source|ForEach-Object { Join-Path $taskRoot $_ })
    & $CompilerPath /nologo /warnaserror /codepage:65001 /target:exe /reference:System.Web.Extensions.dll ('/out:'+$assembly) $sources
    if($LASTEXITCODE -ne 0){throw ($suite.Name+': Core compilation failed.')}
    $suiteArguments=@($suite.Arguments|Where-Object { $_ })
    & $assembly @suiteArguments
    if($LASTEXITCODE -ne 0){throw ($suite.Name+': Core tests failed.')}
}
# -Benchmark: optimised build of the Core load scenes; timings saved under artifacts\core-bench.
if($Benchmark){
    $benchRoot=Join-Path $taskRoot 'artifacts\core-bench'
    [IO.Directory]::CreateDirectory($benchRoot)|Out-Null
    $benchExe=Join-Path $outputRoot 'SimulationBench.exe'
    & $CompilerPath /nologo /warnaserror /optimize+ /codepage:65001 /target:exe ('/out:'+$benchExe) ($coreSources+@(Join-Path $taskRoot 'tests\Core\SimulationBench.cs'))
    if($LASTEXITCODE -ne 0){throw 'SimulationBench: compilation failed.'}
    $benchLines=@(& $benchExe)
    if($LASTEXITCODE -ne 0){throw 'SimulationBench failed.'}
    $worldBenchExe=Join-Path $outputRoot 'WorldBench.exe'
    & $CompilerPath /nologo /warnaserror /optimize+ /codepage:65001 /target:exe ('/out:'+$worldBenchExe) ($coreSources+@((Join-Path $taskRoot 'tests\Core\WorldBench.cs'),(Join-Path $taskRoot 'tests\Core\DiplomacyFixture.cs')))
    if($LASTEXITCODE -ne 0){throw 'WorldBench: compilation failed.'}
    $benchLines+=@(& $worldBenchExe)
    if($LASTEXITCODE -ne 0){throw 'WorldBench failed.'}
    $benchLines|Set-Content -LiteralPath (Join-Path $benchRoot ((Get-Date -Format 'yyyyMMdd-HHmmss')+'.txt')) -Encoding UTF8
    $benchLines
}
Write-Output 'Core only: run Unity integration and human gameplay checks separately; see docs/19_현재상태.md.'
