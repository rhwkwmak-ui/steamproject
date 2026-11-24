[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$issues=[Collections.Generic.List[string]]::new()
$required=@('WORKLOG.md','AGENTS.md','CLAUDE.md','docs\03_공유작업기준_및_문서안내.md','docs\19_현재상태.md','docs\ASSET_LICENSES.md','game\README.md','game\ProjectSettings\ProjectVersion.txt','tools\coordination.ps1','tools\test-core.ps1','tools\unity-prototype.ps1','tools\workspace_migration_20261123.json','README.md','GAME_DESIGN.md','ARCHITECTURE.md','SYSTEMS.md','DEVELOPMENT_ROADMAP.md','TECHNICAL_DECISIONS.md','UI_UX_GUIDE.md','ART_STYLE_GUIDE.md','CHANGELOG.md','docs\25_Unity_CLI_개발지침_SOURCE-002.txt','docs\26_Unity_환경과_자동화_ENV-000.md','docs\27_시스템목록_SYSTEMS-000.md','tools\inspect-unity.ps1','tools\install-unity-cli.ps1','tools\unity-cli.ps1','tools\unity-check.ps1')
foreach($relative in $required){if(!(Test-Path -LiteralPath (Join-Path $root $relative) -PathType Leaf)){$issues.Add('Missing: '+$relative)}}
$documents=@(Get-ChildItem -LiteralPath $root -Filter '*.md' -File)
$documents+=@(Get-ChildItem -LiteralPath (Join-Path $root 'docs') -Filter '*.md' -File)
$documents+=@(Get-ChildItem -LiteralPath (Join-Path $root 'game') -Filter '*.md' -File)
foreach($document in $documents){
 try{$text=[IO.File]::ReadAllText($document.FullName,[Text.UTF8Encoding]::new($false,$true))}catch{$issues.Add('Invalid UTF-8: '+$document.Name);continue}
 if($text -notmatch '(?m)^# '){$issues.Add('Missing title: '+$document.Name)}
 foreach($match in [regex]::Matches($text,'\[[^\]]+\]\(([^)]+)\)')){
  $link=$match.Groups[1].Value.Trim('<','>')
  if($link -match '^(https?://|mailto:|#|codex:)'){continue}
  $target=($link -split '#',2)[0]
  if([string]::IsNullOrWhiteSpace($target)){continue}
  if(!(Test-Path -LiteralPath (Join-Path $document.DirectoryName $target))){$issues.Add('Broken link in '+$document.Name+': '+$link)}
 }
}
foreach($document in @(Get-ChildItem -LiteralPath (Join-Path $root 'docs') -Filter '*.md' -File)){
 # Named ledgers required by user source documents (ASSET_LICENSES: shared rules, OPEN_SOURCE_DEPENDENCIES: SOURCE-003).
 if($document.Name -ne 'ASSET_LICENSES.md' -and $document.Name -ne 'OPEN_SOURCE_DEPENDENCIES.md' -and $document.Name -notmatch '^\d{2}_'){$issues.Add('Unnumbered current doc: '+$document.Name)}
}
$entryBodies=@{}
foreach($entryName in @('AGENTS.md','CLAUDE.md')){
 $entryPath=Join-Path $root $entryName
 if(Test-Path -LiteralPath $entryPath){
  $entryText=[IO.File]::ReadAllText($entryPath)
  foreach($reference in @('WORKLOG.md','docs/03_공유작업기준_및_문서안내.md','docs/19_현재상태.md')){if(!$entryText.Contains($reference)){$issues.Add('Missing startup reference: '+$entryName+' '+$reference)}}
  $entryBodies[$entryName]=($entryText -split '\r?\n',2)[1].Trim()
 }
}
if($entryBodies.Count -eq 2 -and $entryBodies['AGENTS.md'] -cne $entryBodies['CLAUDE.md']){$issues.Add('Entry policies differ.')}
if($issues.Count -gt 0){$issues|ForEach-Object{Write-Output $_};throw ('Workspace check failed: '+$issues.Count)}
[pscustomobject]@{result='passed';current_markdown_checked=$documents.Count;required_files_checked=$required.Count;entry_policies_identical=$true;note='Checks current documents, links, encoding, numbering and shared entry points; excludes frozen archive; does not prove Unity execution or rights.'}|ConvertTo-Json