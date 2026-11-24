# Project-local official CLI. Arguments are forwarded without string evaluation.
$taskCli=Join-Path $PSScriptRoot 'unity-cli\bin\unity.exe'
if(!(Test-Path -LiteralPath $taskCli -PathType Leaf)){throw 'Run tools/install-unity-cli.ps1 first.'}
& $taskCli @args
exit $LASTEXITCODE
