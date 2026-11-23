[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$projectRoot=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$requiredFiles=@(
    'README.md','AGENTS.md','CLAUDE.md','RULES-000.md','WORKFLOW-000.md',
    'STATE-000.md','PLAN-000.md','GDD-000.md','ARCH-000.md','DEC-000.md',
    'IDEA-000.md','REVIEW-000.md','SOURCE-000.txt','SOURCE-001.txt',
    'templates\TASK.md','templates\DECISION.md','templates\SYSTEM.md',
    'scripts\coordination.ps1','coordination\README.md','.gitignore','.gitattributes',
    'docs\README.md','docs\ENGINE-001.md','docs\UIUX-001.md','docs\ART-001.md',
    'docs\AUDIO-001.md','docs\TEST-001.md','docs\ASSET-001.md','docs\DEBT-001.md',
    'docs\02_SystemDesign\PROTO-001.md','game\README.md'
)
$issues=[System.Collections.Generic.List[string]]::new()
foreach($relativePath in $requiredFiles){
    if(!(Test-Path -LiteralPath (Join-Path $projectRoot $relativePath) -PathType Leaf)){
        $issues.Add('Missing: '+$relativePath)
    }
}
$markdownFiles=@(Get-ChildItem -LiteralPath $projectRoot -Filter '*.md' -File)
$coordinationRoot=Join-Path $projectRoot 'coordination'
if(Test-Path -LiteralPath $coordinationRoot){
    $markdownFiles+=@(Get-ChildItem -LiteralPath $coordinationRoot -Filter '*.md' -File)
}
$gameRoot=Join-Path $projectRoot 'game'
if(Test-Path -LiteralPath $gameRoot){
    # Check top-level game guides without traversing generated engine caches.
    $markdownFiles+=@(Get-ChildItem -LiteralPath $gameRoot -Filter '*.md' -File)
}
# Active guides, templates and completed/in-progress task records are checked.
# Historical snapshots and unfinished drafts/reviews are intentionally excluded.
foreach($relativeDirectory in @('docs','templates','coordination\tasks')){
    $directory=Join-Path $projectRoot $relativeDirectory
    if(Test-Path -LiteralPath $directory){
        $markdownFiles+=@(Get-ChildItem -LiteralPath $directory -Filter '*.md' -File -Recurse)
    }
}
$checkedCount=0
foreach($markdownFile in $markdownFiles){
    $relativeName=$markdownFile.FullName.Substring($projectRoot.Length+1)
    try{
        $body=[System.IO.File]::ReadAllText($markdownFile.FullName,[System.Text.UTF8Encoding]::new($false,$true))
    }catch{
        $issues.Add('Unreadable or invalid UTF-8: '+$relativeName)
        continue
    }
    $checkedCount++
    if($body -notmatch '(?m)^# '){$issues.Add('Missing title: '+$relativeName)}
    foreach($linkMatch in [regex]::Matches($body,'\[[^\]]+\]\(([^)]+)\)')){
        $target=$linkMatch.Groups[1].Value.Trim('<','>')
        if($target -match '^(https?://|mailto:|#|codex:)'){continue}
        $target=($target -split '#',2)[0]
        if([string]::IsNullOrWhiteSpace($target)){continue}
        $resolved=Join-Path $markdownFile.DirectoryName $target
        if(!(Test-Path -LiteralPath $resolved)){
            $issues.Add('Broken link in '+$relativeName+': '+$target)
        }
    }
}
$entryBodies=@{}
foreach($entryName in @('AGENTS.md','CLAUDE.md')){
    $entryPath=Join-Path $projectRoot $entryName
    if(Test-Path -LiteralPath $entryPath){
        $entryBody=[System.IO.File]::ReadAllText($entryPath)
        foreach($reference in @('RULES-000.md','WORKFLOW-000.md','STATE-000.md')){
            if(!$entryBody.Contains($reference)){
                $issues.Add('Missing shared reference in '+$entryName+': '+$reference)
            }
        }
        $parts=$entryBody -split '\r?\n',2
        $entryBodies[$entryName]=if($parts.Count -gt 1){$parts[1].Trim()}else{''}
    }
}
if($entryBodies.Count -eq 2 -and $entryBodies['AGENTS.md'] -cne $entryBodies['CLAUDE.md']){
    $issues.Add('AGENTS and CLAUDE policies differ after the title.')
}
if($issues.Count -gt 0){
    $issues|ForEach-Object{Write-Output $_}
    throw ('Document verification failed: '+$issues.Count+' issue(s).')
}
[pscustomobject]@{
    result='passed'
    markdown_files_checked=$checkedCount
    required_files_checked=$requiredFiles.Count
    entry_policies_identical=$true
    note='Checks active document presence, UTF-8, local links and shared entry policies. Does not validate game design, external URLs, gameplay or performance.'
}|ConvertTo-Json