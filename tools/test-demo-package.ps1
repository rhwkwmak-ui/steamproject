# Repackage this workspace's own Windows build and launch the extracted copy in isolation.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dir=Join-Path $root ('artifacts/demo-qa/'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($dir)|Out-Null
& (Join-Path $PSScriptRoot 'package-frontier-demo.ps1')|Out-Null
$zip=Join-Path $root 'builds/demo/LivingNation-Frontier-Demo-Windows.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names=@($archive.Entries.FullName)
    foreach($required in 'LivingNationPrototype.exe','UnityPlayer.dll','LivingNationPrototype_Data/Managed/LivingNation.Core.dll','LivingNationPrototype_Data/Managed/LivingNation.Presentation.dll','데모_안내.txt'){
        if($names -notcontains $required){throw "Missing file: $required"}
    }
    if($names -match '(?i)(^|/)(saves|\.git|UserSettings)/|\.pdb$|integrated-v1\.json|rclone\.conf'){throw 'Private or debug data in archive'}
    $notices=@($names -like 'Notices/*').Count
    if(!$notices){throw 'No notices found'}
}finally{$archive.Dispose()}
[IO.Compression.ZipFile]::ExtractToDirectory($zip,$dir)
$exe=Join-Path $dir 'LivingNationPrototype.exe'
if((Get-FileHash $exe).Hash -ne (Get-FileHash (Join-Path $root 'builds/windows/LivingNationPrototype.exe')).Hash){throw 'Unexpected player binary'}
$log=Join-Path $dir 'qa.log'
$png=Join-Path $dir 'launch.png'
$proc=Start-Process -FilePath $exe -WorkingDirectory $dir -WindowStyle Hidden -PassThru -ArgumentList @('-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',('"'+$log+'"'),'-capture',('"'+$png+'"'),'-captureDelay','3','-economyTab','facilities')
if(!$proc.WaitForExit(60000)){$proc.Kill();throw 'Packaged player timeout'}
if($proc.ExitCode -ne 0 -or !(Test-Path $png) -or !(Select-String $log -Pattern '\[ArtMetrics\]') -or (Select-String $log -Pattern 'Exception:|Assertion failed')){throw "Inspect $log"}
[pscustomobject]@{folder=$dir;entries=$names.Count;notices=$notices;hash=(Get-FileHash $zip).Hash}|ConvertTo-Json
