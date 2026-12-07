[CmdletBinding()]
param(
    [string]$OutDir,
    [int]$Seconds = 8,
    [int]$Width = 1280,
    [int]$Height = 720,
    [string]$Name = 'city',
    [string[]]$Extra = @()
)
# Starts the built Windows player with -capture: the game writes its own frame to PNG after
# $Seconds and quits (Presentation/LaunchCapture.cs). No screen scraping, so other windows on the
# desktop are never recorded. Evidence for visual review, not a gameplay test.
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (!$OutDir) { $OutDir = Join-Path $root ('artifacts\visual\' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
if (![IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path $root $OutDir }
[IO.Directory]::CreateDirectory($OutDir) | Out-Null
$exe = Join-Path $root 'builds\windows\LivingNationPrototype.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Build the player first (tools\unity-check.ps1 -Action Build).' }
$png = Join-Path $OutDir ($Name + '.png')
$log = Join-Path $OutDir 'Player.log'
if (Test-Path -LiteralPath $png) { Remove-Item -LiteralPath $png }
$p = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList (@('-screen-fullscreen','0','-screen-width',$Width,'-screen-height',$Height,'-logFile',('"'+$log+'"'),'-capture',('"'+$png+'"'),'-captureDelay',$Seconds) + $Extra)
if (!$p.WaitForExit(($Seconds + 40) * 1000)) { $p.Kill(); throw 'Player did not finish the capture in time.' }
if (!(Test-Path -LiteralPath $png)) { throw ('No capture written; see ' + $log) }
$worldPng = [IO.Path]::ChangeExtension($png, '.world.png')
if (Test-Path -LiteralPath $worldPng) {
    Add-Type -AssemblyName System.Drawing
    $bitmap = [Drawing.Bitmap]::new($worldPng)
    try {
        $visibleSamples = 0
        $step = [Math]::Max(1, [int]($bitmap.Width / 32))
        for ($y = 0; $y -lt $bitmap.Height; $y += $step) {
            for ($x = 0; $x -lt $bitmap.Width; $x += $step) {
                $pixel = $bitmap.GetPixel($x, $y)
                if (([int]$pixel.R + [int]$pixel.G + [int]$pixel.B) -gt 24) { $visibleSamples++ }
            }
        }
        if ($visibleSamples -eq 0) { throw ('World capture is black; inspect ' + $worldPng) }
    } finally { $bitmap.Dispose() }
}
Write-Output $png
