[CmdletBinding()]
param([string]$UnityPath)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$taskProject=Join-Path $taskRoot 'game'
$taskVersionText=Get-Content -LiteralPath (Join-Path $taskProject 'ProjectSettings\ProjectVersion.txt') -Raw
if($taskVersionText -notmatch 'm_EditorVersion:\s*(\S+)'){throw 'Editor pin missing.'}
$taskVersion=$Matches[1]
if(!$UnityPath){$UnityPath=Join-Path ${env:ProgramFiles} ('Unity\Hub\Editor\'+$taskVersion+'\Editor\Unity.exe')}
$taskReport=[ordered]@{checked_utc=[datetime]::UtcNow.ToString('o');workspace=$taskRoot;os_version=[Environment]::OSVersion.Version.ToString();process_64bit=([IntPtr]::Size -eq 8);editor_pin=$taskVersion;editor_path=$UnityPath;editor_exists=(Test-Path -LiteralPath $UnityPath -PathType Leaf);cli_version=$null;installed_editors=@();logged_in=$null;license_active=$null;terms_accepted=$null;connected_project_instances=@();git_first_commit=$false;git_identity_configured=$false;notes=@()}
$taskCli=Join-Path $PSScriptRoot 'unity-cli\bin\unity.exe'
function Read-TaskCliJson([string[]]$Arguments){
 $taskRaw=& $taskCli @Arguments --json --non-interactive 2>$null
 if($LASTEXITCODE -ne 0){throw ('CLI query failed: '+($Arguments -join ' '))}
 return (($taskRaw|Out-String)|ConvertFrom-Json)
}
if(Test-Path -LiteralPath $taskCli){
 try{
  $taskReport.cli_version=(& $taskCli --version | Out-String).Trim()
  $taskEditors=Read-TaskCliJson @('editors','-i')
  $taskReport.installed_editors=@($taskEditors.data.items|Select-Object version,location)
  $taskAuth=Read-TaskCliJson @('auth','status');$taskReport.logged_in=$taskAuth.data.loggedIn
  $taskLicense=Read-TaskCliJson @('license','status');$taskReport.license_active=$taskLicense.data.active
  $taskTerms=Read-TaskCliJson @('terms','status',$taskVersion)
  $taskReport.terms_accepted=@($taskTerms.data.items|Where-Object version -eq $taskVersion|Select-Object -First 1).accepted
  $taskPipeline=Read-TaskCliJson @('pipeline','editors')
  # Never include user/account/license IDs or another project's process arguments.
  $taskReport.connected_project_instances=@($taskPipeline.data.instances|Where-Object {$_.projectPath -eq $taskProject}|Select-Object projectPath,version,pid)
 }catch{$taskReport.notes+=('CLI queries incomplete: '+$_.Exception.Message)}
}else{$taskReport.notes+='Project-local CLI missing. Run tools/install-unity-cli.ps1.'}
if(Get-Command git -ErrorAction SilentlyContinue){
 $taskHead=& git -C $taskRoot rev-parse --verify HEAD 2>$null;$taskReport.git_first_commit=($LASTEXITCODE -eq 0)
 $taskName=& git -C $taskRoot config user.name;$taskEmail=& git -C $taskRoot config user.email
 $taskReport.git_identity_configured=(![string]::IsNullOrWhiteSpace($taskName) -and ![string]::IsNullOrWhiteSpace($taskEmail))
}
$taskOutput=Join-Path $taskRoot 'artifacts\environment'
[IO.Directory]::CreateDirectory($taskOutput)|Out-Null
$taskPath=Join-Path $taskOutput ((Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8)+'.json')
$taskReport|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $taskPath -Encoding UTF8
$taskReport|ConvertTo-Json -Depth 8
Write-Output ('Evidence: '+$taskPath)
