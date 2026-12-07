$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
$sha = git rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve HEAD.' }
$folder = [IO.Directory]::CreateDirectory((Join-Path (Get-Location) 'artifacts/backup'))
$bundle = Join-Path $folder.FullName "drive-$sha-$PID.bundle"
git bundle create $bundle HEAD --branches
if ($LASTEXITCODE -ne 0) { throw 'Bundle creation failed.' }
git bundle verify $bundle
if ($LASTEXITCODE -ne 0) { throw 'Invalid bundle.' }
if ((git bundle list-heads $bundle HEAD) -ne "$sha HEAD") { throw 'HEAD moved. Retry backup.' }
$bin = (Get-Command rclone.exe -ErrorAction SilentlyContinue).Source
if (!$bin) {
    $bin = Get-ChildItem "$env:LOCALAPPDATA/Microsoft/WinGet/Packages/Rclone.Rclone*" -Recurse -Filter rclone.exe |
        Select-Object -First 1 -ExpandProperty FullName
}
if (!$bin -or ((& $bin listremotes) -notcontains 'steamproject-drive:')) { throw "Google Drive not connected. Local backup: $bundle" }
$target = "steamproject-drive:STAEM_MAKER/commits/$sha.bundle"
& $bin copyto $bundle $target --checksum
if ($LASTEXITCODE -ne 0) { throw "Upload failed. Local backup: $bundle" }
$digest = & $bin md5sum $target
if ($LASTEXITCODE -ne 0 -or (($digest -split '\s+')[0] -ne (Get-FileHash $bundle -Algorithm MD5).Hash)) {
    throw "Drive checksum mismatch. Local backup: $bundle"
}
Remove-Item -LiteralPath $bundle
Write-Output "Verified Google Drive backup: $target"
