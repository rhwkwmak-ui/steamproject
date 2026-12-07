[CmdletBinding()]
param(
    [string]$RemoteUrl,
    [string]$CreateRepoName,
    [ValidateSet('private', 'public')]
    [string]$Visibility = 'private',
    [string]$CommitMessage,
    [switch]$SkipPush
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))

$gitCandidates = @(
    'git',
    'C:\Program Files\Git\cmd\git.exe',
    'C:\Program Files (x86)\Git\cmd\git.exe',
    "$env:LOCALAPPDATA\Programs\Git\cmd\git.exe"
)
$gitExe = $null
foreach ($c in $gitCandidates) {
    $cmd = Get-Command $c -ErrorAction SilentlyContinue
    if ($cmd) { $gitExe = $cmd.Source; break }
    if (Test-Path -LiteralPath $c) { $gitExe = $c; break }
}
if (!$gitExe) { throw 'Git executable not found.' }

$ghCandidates = @(
    'gh',
    'C:\Program Files\GitHub CLI\gh.exe',
    "$env:LOCALAPPDATA\Programs\GitHub CLI\gh.exe"
)
$ghExe = $null
foreach ($c in $ghCandidates) {
    $cmd = Get-Command $c -ErrorAction SilentlyContinue
    if ($cmd) { $ghExe = $cmd.Source; break }
    if (Test-Path -LiteralPath $c) { $ghExe = $c; break }
}

Push-Location -LiteralPath $repoRoot
try {
    # 1) Verify workspace markdown & shared entry integrity first
    & (Join-Path $PSScriptRoot 'check_workspace.ps1') | Out-Null

    # 2) Optional commit of tracked/project files (respecting .gitignore)
    if (![string]::IsNullOrWhiteSpace($CommitMessage)) {
        & $gitExe add -A
        $pending = @(& $gitExe status --porcelain)
        if ($pending.Count -gt 0) {
            & $gitExe commit -m $CommitMessage
            if ($LASTEXITCODE -ne 0) { throw 'git commit failed.' }
        } else {
            Write-Output 'Working tree already clean; skipping commit.'
        }
    }

    # 3) Always refresh portable offline Git bundle in artifacts/backup/
    $backupDir = Join-Path $repoRoot 'artifacts\backup'
    [IO.Directory]::CreateDirectory($backupDir) | Out-Null
    $stamp = (Get-Date).ToString('yyyyMMdd-HHmmss')
    $bundlePath = Join-Path $backupDir ("living-nation-main-$stamp.bundle")
    $latestBundlePath = Join-Path $backupDir 'living-nation-latest.bundle'
    & $gitExe bundle create $bundlePath --all
    if ($LASTEXITCODE -ne 0) { throw 'git bundle create failed.' }
    Copy-Item -LiteralPath $bundlePath -Destination $latestBundlePath -Force
    & $gitExe bundle verify $latestBundlePath | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'git bundle verify failed.' }

    $headSha = (& $gitExe rev-parse HEAD).Trim()

    # 4) Configure or create GitHub remote if requested
    if (![string]::IsNullOrWhiteSpace($RemoteUrl)) {
        $existingRemotes = @(& $gitExe remote)
        if ($existingRemotes -contains 'origin') {
            & $gitExe remote set-url origin $RemoteUrl
        } else {
            & $gitExe remote add origin $RemoteUrl
        }
        if ($LASTEXITCODE -ne 0) { throw 'Failed to configure git remote origin.' }
    } elseif (![string]::IsNullOrWhiteSpace($CreateRepoName)) {
        if (!$ghExe) { throw 'GitHub CLI (gh) not found; pass -RemoteUrl instead.' }
        & $ghExe auth status | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw 'GitHub CLI is not logged in. Run "gh auth login" first or pass -RemoteUrl <https://github.com/OWNER/REPO.git>.'
        }
        $visFlag = if ($Visibility -eq 'public') { '--public' } else { '--private' }
        & $ghExe repo create $CreateRepoName $visFlag --source . --remote origin
        if ($LASTEXITCODE -ne 0) { throw 'gh repo create failed.' }
    }

    $originUrl = ''
    $remotes = @(& $gitExe remote)
    if ($remotes -contains 'origin') {
        $originUrl = (& $gitExe remote get-url origin).Trim()
    }

    $pushed = $false
    $pushNote = ''
    if ($SkipPush) {
        $pushNote = 'SkipPush specified; local commit and bundle completed.'
    } elseif ([string]::IsNullOrWhiteSpace($originUrl)) {
        $pushNote = 'No origin remote configured yet. Re-run with -RemoteUrl https://github.com/<OWNER>/<REPO>.git (or run gh auth login and pass -CreateRepoName <REPO>).'
    } else {
        $branch = (& $gitExe rev-parse --abbrev-ref HEAD).Trim()
        & $gitExe push -u origin $branch
        if ($LASTEXITCODE -ne 0) {
            throw "git push to $originUrl failed (check GitHub authentication or repository permissions)."
        }
        $pushed = $true
        $pushNote = "Pushed $branch ($headSha) to $originUrl."
    }

    [pscustomobject]@{
        head_commit = $headSha
        bundle_path = $bundlePath
        latest_bundle = $latestBundlePath
        origin_url = $originUrl
        pushed_to_github = $pushed
        note = $pushNote
    } | ConvertTo-Json -Depth 3
}
finally {
    Pop-Location
}
