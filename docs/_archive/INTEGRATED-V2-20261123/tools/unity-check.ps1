[CmdletBinding()]
param(
 [ValidateSet('Compile','EditMode','PlayMode','Build')][string]$Action='Compile',
 [string]$UnityPath,
 [ValidateRange(30,3600)][int]$TimeoutSeconds=600
)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$taskProject=Join-Path $taskRoot 'game'
$taskVersionText=Get-Content -LiteralPath (Join-Path $taskProject 'ProjectSettings\ProjectVersion.txt') -Raw
if($taskVersionText -notmatch 'm_EditorVersion:\s*(\S+)'){throw 'Missing pinned Editor version.'}
$taskVersion=$Matches[1]
if(!$UnityPath){$UnityPath=Join-Path ${env:ProgramFiles} ('Unity\Hub\Editor\'+$taskVersion+'\Editor\Unity.exe')}
if(!(Test-Path -LiteralPath $UnityPath -PathType Leaf)){throw ('Pinned Editor missing: '+$taskVersion)}
if((Get-Item -LiteralPath $UnityPath).VersionInfo.ProductVersion -notlike ($taskVersion+'*')){throw 'Editor version does not match ProjectVersion.txt.'}
# Do not kill, take over, or start a second Editor on somebody else's open project.
$taskLockPath=Join-Path $taskProject 'Temp\UnityLockfile'
if(Test-Path -LiteralPath $taskLockPath){
 try{$taskLockProbe=[IO.File]::Open($taskLockPath,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None);$taskLockProbe.Dispose()}
 catch{throw 'Project is locked by an Editor. Close it normally or use live Pipeline commands.'}
}
$taskRun=Join-Path $taskRoot ('artifacts\unity\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8)+'-'+$Action)
[IO.Directory]::CreateDirectory($taskRun)|Out-Null
$taskLog=Join-Path $taskRun 'Editor.log'
$taskXml=Join-Path $taskRun 'results.xml'
$taskArgs=@('-batchmode','-projectPath',('"'+$taskProject+'"'),'-logFile',('"'+$taskLog+'"'))
if($Action -eq 'Compile'){$taskArgs+=@('-quit','-nographics','-executeMethod','LivingNation.Editor.PrototypeBuild.ValidateProject')}
elseif($Action -eq 'Build'){$taskArgs+=@('-quit','-nographics','-executeMethod','LivingNation.Editor.PrototypeBuild.BuildWindows')}
else{$taskArgs+=@('-runTests','-testPlatform',$Action,'-testResults',('"'+$taskXml+'"'))}
$taskStarted=[datetime]::UtcNow
$taskSummary=[ordered]@{action=$Action;editor=$taskVersion;started_utc=$taskStarted.ToString('o');status='failed';exit_code=$null;log=$taskLog;test_results=$null;note='Batch verification does not prove human gameplay or visual quality.'}
try{
 $taskProcess=Start-Process -FilePath $UnityPath -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
 Write-Output ('Unity '+$Action+' started. Log: '+$taskLog)
 if(!$taskProcess.WaitForExit($TimeoutSeconds*1000)){
  # Only terminate the exact process this runner created, never other Editors.
  $taskProcess.Kill(); $taskProcess.WaitForExit(); throw 'Unity verification timed out.'
 }
 $taskProcess.Refresh(); $taskSummary.exit_code=$taskProcess.ExitCode
 if($taskProcess.ExitCode -ne 0){throw ('Unity exited with '+$taskProcess.ExitCode)}
 if(!(Test-Path -LiteralPath $taskLog)){throw 'No Editor log produced.'}
 $taskText=[IO.File]::ReadAllText($taskLog)
 if($Action -eq 'Compile' -and !$taskText.Contains('LIVING_NATION_VALIDATION_PASSED')){throw 'Validation entry point did not complete.'}
 if($Action -eq 'Build'){
  $taskPlayer=Join-Path $taskRoot 'builds\windows\LivingNationPrototype.exe'
    $taskReceiptPath=Join-Path $taskRoot 'builds\windows\build-receipt.json'
  if(!$taskText.Contains('Prototype Windows build succeeded:') -or !(Test-Path -LiteralPath $taskPlayer) -or !(Test-Path -LiteralPath $taskReceiptPath)){throw 'Successful build report or player missing.'}
  $taskReceipt=Get-Content -LiteralPath $taskReceiptPath -Raw|ConvertFrom-Json
  if($taskReceipt.result -ne 'Succeeded' -or $taskReceipt.editor -ne $taskVersion -or ([datetime]$taskReceipt.finishedUtc).ToUniversalTime() -lt $taskStarted){throw 'No fresh successful BuildReport receipt.'}
 }
 if($Action -eq 'EditMode' -or $Action -eq 'PlayMode'){
  if(!(Test-Path -LiteralPath $taskXml)){throw 'Test results missing; zero tests is not a pass.'}
  [xml]$taskResults=Get-Content -LiteralPath $taskXml -Raw
  $taskSuite=$taskResults.'test-run'
  if(!$taskSuite -or [int]$taskSuite.total -le 0 -or $taskSuite.result -ne 'Passed' -or [int]$taskSuite.failed -ne 0 -or [int]$taskSuite.passed -ne [int]$taskSuite.total){throw 'Tests failed, were skipped, or did not run.'}
  $taskSummary.test_results=@{total=[int]$taskSuite.total;passed=[int]$taskSuite.passed;path=$taskXml}
 }
 $taskSummary.status='passed'
 Write-Output ('Passed: '+$Action)
}catch{$taskSummary.error=$_.Exception.Message;throw}
finally{
 $taskSummary.finished_utc=[datetime]::UtcNow.ToString('o')
 $taskSummary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $taskRun 'summary.json') -Encoding UTF8
 Write-Output ('Evidence: '+$taskRun)
}
