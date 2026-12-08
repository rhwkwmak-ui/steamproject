[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$player = Join-Path $project 'builds/windows'
if (!(Test-Path -LiteralPath (Join-Path $player 'LivingNationPrototype.exe'))) { throw 'Windows player build required.' }
$release = Join-Path $project 'builds/demo'
[IO.Directory]::CreateDirectory($release) | Out-Null
$zip = Join-Path $release 'LivingNation-Frontier-Demo-Windows.zip'
$temporary = Join-Path $release ("frontier-" + [guid]::NewGuid() + ".zip")
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($temporary, 'Create')
try {
    foreach ($file in Get-ChildItem -LiteralPath $player -File -Recurse) {
        if ($file.Extension -eq '.pdb' -or $file.Name -eq 'build-receipt.json') { continue }
        $entry = $file.FullName.Substring($player.Length + 1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry) | Out-Null
    }
    $guide = Join-Path $project 'game/데모_안내.txt'
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $guide, '데모_안내.txt') | Out-Null
    foreach ($pkg in Get-ChildItem -Directory (Join-Path $project 'game/Library/PackageCache')) {
        foreach ($notice in Get-ChildItem -LiteralPath $pkg.FullName -File | Where-Object Name -Match '^(LICENSE|Third Party Notices|Third_Party_Notices)(\.|$)') {
            $entry = 'Notices/' + $pkg.Name + '/' + $notice.Name
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $notice.FullName, $entry) | Out-Null
        }
    }
} finally {
    $archive.Dispose()
}
Move-Item -LiteralPath $temporary -Destination $zip -Force
Get-Item -LiteralPath $zip | Select-Object FullName,Length
