[CmdletBinding()]
param([ValidateSet('Open','Build')][string]$Action='Open',[string]$UnityPath)
$ErrorActionPreference='Stop'
if($Action -eq 'Build'){
 if($UnityPath){& (Join-Path $PSScriptRoot 'unity-check.ps1') -Action Build -UnityPath $UnityPath}
 else{& (Join-Path $PSScriptRoot 'unity-check.ps1') -Action Build}
 return
}
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$taskProject=Join-Path $taskRoot 'game'
$taskVersionText=Get-Content -LiteralPath (Join-Path $taskProject 'ProjectSettings\ProjectVersion.txt') -Raw
if($taskVersionText -notmatch 'm_EditorVersion:\s*(\S+)'){throw 'Missing pinned Editor version.'}
$taskVersion=$Matches[1]
if(!$UnityPath){$UnityPath=Join-Path ${env:ProgramFiles} ('Unity\Hub\Editor\'+$taskVersion+'\Editor\Unity.exe')}
if(!(Test-Path -LiteralPath $UnityPath -PathType Leaf)){throw ('Install Unity '+$taskVersion+' or supply -UnityPath. See docs/26_Unity_환경과_자동화_ENV-000.md.')}
if((Get-Item -LiteralPath $UnityPath).VersionInfo.ProductVersion -notlike ($taskVersion+'*')){throw 'Pinned Editor version mismatch.'}
# Open is the explicit interactive command for the user's Editor window.
Start-Process -FilePath $UnityPath -ArgumentList @('-projectPath',('"'+$taskProject+'"')) -WindowStyle Normal|Out-Null
Write-Output 'Editor launch requested. Open Assets/Game/Scenes/Prototype.unity and press Play.'
