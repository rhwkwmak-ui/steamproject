param([string]$OutDir='artifacts/visual/ReleaseQA')
$ErrorActionPreference='Stop'
$cases=@(
    @{Name='ministers';Width=1280;Height=720;Extra=@('-economyTab','ministers')},
    @{Name='ledger';Width=1024;Height=768;Extra=@('-economyTab','ledger')},
    @{Name='wide';Width=1920;Height=810;Extra=@('-realmPanel','grail','-previewHeroes')},
    @{Name='desktop';Width=1920;Height=1080;Extra=@()}
)
foreach($case in $cases){
    $folder=Join-Path $OutDir $case.Name
    & (Join-Path $PSScriptRoot 'capture-player.ps1') @case -OutDir $folder -Seconds 3 |Out-Null
    $log=Join-Path $folder 'Player.log'
    $metrics=Select-String -Path $log -Pattern '\[ArtMetrics\] (\d+)x(\d+)'|Select-Object -Last 1
    if(!$metrics -or (Select-String -Path $log -Pattern 'Exception:|Assertion failed')){throw "Check player log $log"}
    $actual=$metrics.Matches[0].Groups[1].Value+'x'+$metrics.Matches[0].Groups[2].Value
    if($actual -ne "$($case.Width)x$($case.Height)"){throw "Requested resolution unavailable. Actual $actual in $log"}
    Write-Output "$($case.Name) $actual"
}
