[CmdletBinding()]
param(
    [ValidateSet('Open','Build')][string]$Action='Open',
    [string]$UnityPath
)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$gameRoot=Join-Path $taskRoot 'game'
$expectedVersion='6000.3.29f1'
if([string]::IsNullOrWhiteSpace($UnityPath)){
    $UnityPath=Join-Path ${env:ProgramFiles} ('Unity\Hub\Editor\'+$expectedVersion+'\Editor\Unity.exe')
}
if(!(Test-Path -LiteralPath $UnityPath -PathType Leaf)){
    throw ('Unity editor not found. Install '+$expectedVersion+' through Unity Hub and sign in, or supply -UnityPath. See game/README.md.')
}
$version=(Get-Item -LiteralPath $UnityPath).VersionInfo.ProductVersion
if($version -notlike ($expectedVersion+'*')){throw ('Expected '+$expectedVersion+'; found '+$version)}
# Windows paths cannot contain double quotes. Explicit quoting preserves paths with spaces.
$arguments=@('-projectPath',('"'+$gameRoot+'"'))
if($Action -eq 'Open'){
    Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Normal | Out-Null
    Write-Output 'Editor launch requested. Open Assets/Game/Scenes/Prototype.unity and press Play.'
    return
}
$logRoot=Join-Path $taskRoot 'logs'
[IO.Directory]::CreateDirectory($logRoot)|Out-Null
$logPath=Join-Path $logRoot 'unity-build.log'
$arguments+=@('-batchmode','-quit','-nographics','-executeMethod','LivingNation.Editor.PrototypeBuild.BuildWindows','-logFile',('"'+$logPath+'"'))
$process=Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if($process.ExitCode -ne 0){throw ('Unity build failed. Read '+$logPath)}
$player=Join-Path $taskRoot 'builds\windows\LivingNationPrototype.exe'
if(!(Test-Path -LiteralPath $player)){throw ('Unity returned without a player. Read '+$logPath)}
Write-Output ('Build output: '+$player+'; run it to verify actual gameplay.')