[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$projectRoot=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$requiredFiles=@('README.md','AGENTS.md','CLAUDE.md','RULES-000.md','WORKFLOW-000.md','STATE-000.md','PLAN-000.md','GDD-000.md','ARCH-000.md','DEC-000.md','IDEA-000.md','REVIEW-000.md','SOURCE-000.txt','templates\TASK.md','scripts\coordination.ps1')
$issues=[System.Collections.Generic.List[string]]::new()
foreach ($relativePath in $requiredFiles) { if (!(Test-Path -LiteralPath (Join-Path $projectRoot $relativePath))) { $issues.Add('Missing: '+$relativePath) } }
$checkedCount=0
$markdownFiles=@(Get-ChildItem -LiteralPath $projectRoot -Filter '*.md' -File)
$markdownFiles+=@(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'coordination') -Filter '*.md' -File)
foreach ($markdownFile in $markdownFiles) {
    $body=[System.IO.File]::ReadAllText($markdownFile.FullName,[System.Text.UTF8Encoding]::new($false,$true))
    $checkedCount++
    if ($body -notmatch '(?m)^# ') { $issues.Add('Missing title: '+$markdownFile.Name) }
    foreach ($linkMatch in [regex]::Matches($body,'\[[^\]]+\]\(([^)]+)\)')) {
        $target=$linkMatch.Groups[1].Value.Trim('<','>')
        if ($target -match '^(https?://|mailto:|#|codex:)') { continue }
        $target=($target -split '#',2)[0]
        if ([string]::IsNullOrWhiteSpace($target)) { continue }
        $resolved=Join-Path $markdownFile.DirectoryName $target
        if (!(Test-Path -LiteralPath $resolved)) { $issues.Add('Broken link in '+$markdownFile.Name+': '+$target) }
    }
}
foreach ($entryName in @('AGENTS.md','CLAUDE.md')) {
    $entryPath=Join-Path $projectRoot $entryName
    if (Test-Path -LiteralPath $entryPath) {
        $entryBody=[System.IO.File]::ReadAllText($entryPath)
        foreach ($reference in @('RULES-000.md','WORKFLOW-000.md','STATE-000.md')) { if (!$entryBody.Contains($reference)) { $issues.Add('Missing shared reference in '+$entryName+': '+$reference) } }
    }
}
if ($issues.Count -gt 0) { $issues | ForEach-Object { Write-Output $_ }; throw ('Document verification failed: '+$issues.Count+' issue(s).') }
[pscustomobject]@{result='passed'; markdown_files_checked=$checkedCount; required_files_checked=$requiredFiles.Count; note='Checks document presence, UTF-8, links and entry references; design correctness requires review.'} | ConvertTo-Json