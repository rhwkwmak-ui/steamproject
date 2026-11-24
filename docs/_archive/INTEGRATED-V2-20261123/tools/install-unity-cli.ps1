[CmdletBinding()]
param([string]$Version='1.0.1')
$ErrorActionPreference='Stop'
if($Version -notmatch '^\d+\.\d+\.\d+([-.][a-zA-Z0-9.-]+)?$'){throw 'Invalid version.'}
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$taskDir=Join-Path $PSScriptRoot 'unity-cli'
[IO.Directory]::CreateDirectory($taskDir)|Out-Null
$taskManifestUrl='https://public-cdn.cloud.unity3d.com/hub/prod/cli/'+$Version+'/latest.json'
$taskManifest=Invoke-RestMethod -Uri $taskManifestUrl
if($taskManifest.version -cne $Version){throw 'Manifest version mismatch.'}
$taskPlatform=if($env:PROCESSOR_ARCHITECTURE -eq 'ARM64'){'win32-arm64'}else{'win32-x64'}
$taskBinary=$taskManifest.binaries.$taskPlatform
if(!$taskBinary -or $taskBinary.filename -notmatch '^unity-windows-(x64|arm64)\.exe$'){throw 'Unsupported binary manifest.'}
$taskBinDir=Join-Path $taskDir 'bin'
[IO.Directory]::CreateDirectory($taskBinDir)|Out-Null
$taskTarget=Join-Path $taskBinDir 'unity.exe'
if(Test-Path -LiteralPath $taskTarget){
 if((Get-FileHash -LiteralPath $taskTarget -Algorithm SHA256).Hash -ieq $taskBinary.sha256){Write-Output 'Verified CLI already installed.';return}
 throw 'Existing CLI differs. Inspect it before replacement.'
}
$taskStaging=Join-Path $taskDir ('download-'+[guid]::NewGuid().ToString('N')+'.exe')
Invoke-WebRequest -Uri ('https://public-cdn.cloud.unity3d.com/hub/prod/cli/'+$Version+'/'+$taskBinary.filename) -OutFile $taskStaging
if((Get-FileHash -LiteralPath $taskStaging -Algorithm SHA256).Hash -ine $taskBinary.sha256){throw 'Checksum mismatch. Staging retained; not executed.'}
if((Get-AuthenticodeSignature -LiteralPath $taskStaging).Status -ne 'Valid'){throw 'Invalid signature. Staging retained; not executed.'}
[IO.File]::Move($taskStaging,$taskTarget)
$taskManifest | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $taskDir 'manifest.json') -Encoding UTF8
& $taskTarget --version
if($LASTEXITCODE -ne 0){throw 'Installed CLI failed to start.'}
# No global PATH/agent configuration, login, terms acceptance or Editor installation.
