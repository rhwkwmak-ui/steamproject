[CmdletBinding()]
param(
    [ValidateSet('Status','Claim','Release')][string]$Action='Status',
    [ValidatePattern('^[a-z0-9][a-z0-9-]{0,63}$')][string]$Scope='shared-docs',
    [string]$Owner,
    [string]$TaskId,
    [string]$Token
)
$ErrorActionPreference='Stop'
$projectRoot=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$lockRoot=Join-Path $projectRoot 'coordination\locks'
$lockPath=Join-Path $lockRoot ($Scope+'.json')
if ($Action -eq 'Status') {
    $activeLocks=@()
    if (Test-Path -LiteralPath $lockRoot) {
        foreach ($lockFile in @(Get-ChildItem -LiteralPath $lockRoot -Filter '*.json' -File)) {
            $entry=Get-Content -LiteralPath $lockFile.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
            $activeLocks += [pscustomobject]@{scope=$entry.scope; owner=$entry.owner; task_id=$entry.task_id; acquired_at_utc=$entry.acquired_at_utc}
        }
    }
    ConvertTo-Json -InputObject $activeLocks -Depth 4
    return
}
if ([string]::IsNullOrWhiteSpace($Owner) -or [string]::IsNullOrWhiteSpace($TaskId)) { throw 'Owner and TaskId are required.' }
if ($Action -eq 'Claim') {
    New-Item -ItemType Directory -Path $lockRoot -Force | Out-Null
    $claimToken=[guid]::NewGuid().ToString('N')
    $payload=[ordered]@{schema_version=1; scope=$Scope; owner=$Owner; task_id=$TaskId; token=$claimToken; acquired_at_utc=[DateTime]::UtcNow.ToString('o'); process_id=$PID}
    $stream=$null
    $created=$false
    try {
        $stream=[System.IO.FileStream]::new($lockPath,[System.IO.FileMode]::CreateNew,[System.IO.FileAccess]::Write,[System.IO.FileShare]::None)
        $created=$true
        $bytes=[System.Text.UTF8Encoding]::new($false).GetBytes(($payload | ConvertTo-Json -Depth 4))
        $stream.Write($bytes,0,$bytes.Length)
        $stream.Flush()
    } catch {
        if ($null -ne $stream) { $stream.Dispose(); $stream=$null }
        if ($created -and (Test-Path -LiteralPath $lockPath)) { Remove-Item -LiteralPath $lockPath -Force }
        throw
    } finally {
        if ($null -ne $stream) { $stream.Dispose() }
    }
    $payload | ConvertTo-Json -Depth 4
    return
}
if ([string]::IsNullOrWhiteSpace($Token)) { throw 'Token is required to release a claim.' }
if (!(Test-Path -LiteralPath $lockPath)) { throw 'No matching claim exists.' }
$currentClaim=Get-Content -LiteralPath $lockPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($currentClaim.scope -cne $Scope -or $currentClaim.owner -cne $Owner -or $currentClaim.task_id -cne $TaskId -or $currentClaim.token -cne $Token) { throw 'Claim ownership or token does not match. The claim was not removed.' }
Remove-Item -LiteralPath $lockPath -Force
[pscustomobject]@{released=$true; scope=$Scope; owner=$Owner; task_id=$TaskId} | ConvertTo-Json