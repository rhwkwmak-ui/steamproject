[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'

# Multi-AI Visual Quality Gate (ART-002 / R30).
# Verifies concept reference files, DioramaKit 3D binary integrity, exact PNG dimensions,
# Unity .meta Point/no-mipmap/uncompressed/maxSize invariants, and required URP shaders.
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$res = Join-Path $root 'game\Assets\Game\Resources'
$issues = [Collections.Generic.List[string]]::new()

# 1. Approved concept references
$refs = @(
    'docs\art\concept-references\quarterview_50deg_reference.jpg',
    'docs\art\concept-references\orthogonal_topview_reference.jpg',
    'docs\art\concept-references\elden_ring_hd2d_limgrave.jpg',
    'docs\45_HD2D_아트품질_시스템표준_ART-002.md'
)
foreach ($r in $refs) {
    if (!(Test-Path -LiteralPath (Join-Path $root $r) -PathType Leaf)) {
        $issues.Add("Missing concept/standard file: $r")
    }
}

# 2. Required URP shaders
$shaders = @('DioramaSolid.shader', 'HighlandField.shader', 'PixelSpriteLit.shader', 'SpriteShadow.shader', 'OverlaySprite.shader')
foreach ($s in $shaders) {
    $sp = Join-Path $res $s
    if (!(Test-Path -LiteralPath $sp -PathType Leaf)) { $issues.Add("Missing shader: $s") }
    if (!(Test-Path -LiteralPath ($sp + '.meta') -PathType Leaf)) { $issues.Add("Missing shader meta: $s.meta") }
}

# 3. DioramaKit.bytes binary contract
$kitBytes = Join-Path $res 'DioramaKit.bytes'
if (!(Test-Path -LiteralPath $kitBytes -PathType Leaf)) {
    $issues.Add('Missing DioramaKit.bytes (run: node tools/art-pipeline.mjs)')
} else {
    $raw = [IO.File]::ReadAllBytes($kitBytes)
    if ($raw.Length -lt 16) {
        $issues.Add('DioramaKit.bytes truncated')
    } else {
        $magic = [BitConverter]::ToInt32($raw, 0)
        $count = [BitConverter]::ToInt32($raw, 4)
        if ($magic -ne 0x4B495431) { $issues.Add("Invalid DioramaKit magic: $magic") }
        if ($count -lt 65) { $issues.Add("DioramaKit model count too low: $count (expected >= 65 including Elden Ring landmarks)") }
    }
    if (!(Test-Path -LiteralPath ($kitBytes + '.meta') -PathType Leaf)) {
        $issues.Add('Missing DioramaKit.bytes.meta')
    }
}

# 4. PNG dimensions + Point/no-mipmap/uncompressed/maxSize .meta invariants
$expectedPngs = @(
    @{ Name='DioramaKit.png';   W=1024; H=512;  MinMax=1024 },
    @{ Name='RealmActors.png';  W=960;  H=3584; MinMax=4096 },
    @{ Name='RealmHeroes.png';  W=960;  H=1152; MinMax=2048 },
    @{ Name='RealmDragon.png';  W=640;  H=128;  MinMax=1024 },
    @{ Name='CrownFigures.png'; W=1920; H=2688; MinMax=4096 },
    @{ Name='CrownHeroes.png';  W=1920; H=864;  MinMax=2048 },
    @{ Name='CrownSeats.png';   W=1536; H=1536; MinMax=2048 },
    @{ Name='CrownHomes.png';   W=768;  H=768;  MinMax=1024 },
    @{ Name='CrownDistricts.png';W=768; H=192;  MinMax=1024 },
    @{ Name='CrownGrove.png';   W=512;  H=160;  MinMax=1024 },
    @{ Name='CrownEmber.png';   W=1024; H=256;  MinMax=1024 },
    @{ Name='CrownIcons.png';   W=768;  H=64;   MinMax=1024 },
    @{ Name='CrownCommands.png';W=768;  H=192;  MinMax=1024 },
    @{ Name='CrownFrame.png';   W=48;   H=48;   MinMax=512 },
    @{ Name='CrownPeaks.png';   W=576;  H=152;  MinMax=1024; Point=$true },
    @{ Name='CrownMystic.png';  W=768;  H=64;   MinMax=1024; Point=$false }
)

foreach ($spec in $expectedPngs) {
    $fp = Join-Path $res $spec.Name
    if (!(Test-Path -LiteralPath $fp -PathType Leaf)) {
        $issues.Add("Missing texture: $($spec.Name)")
        continue
    }
    $bytes = [IO.File]::ReadAllBytes($fp)
    if ($bytes.Length -lt 24) {
        $issues.Add("Corrupt PNG: $($spec.Name)")
        continue
    }
    $w = ([int]$bytes[16] -shl 24) -bor ([int]$bytes[17] -shl 16) -bor ([int]$bytes[18] -shl 8) -bor [int]$bytes[19]
    $h = ([int]$bytes[20] -shl 24) -bor ([int]$bytes[21] -shl 16) -bor ([int]$bytes[22] -shl 8) -bor [int]$bytes[23]
    if ($w -ne $spec.W -or $h -ne $spec.H) {
        $issues.Add("Texture size mismatch for $($spec.Name): got ${w}x${h}, expected $($spec.W)x$($spec.H)")
    }
    $metaPath = $fp + '.meta'
    if (!(Test-Path -LiteralPath $metaPath -PathType Leaf)) {
        $issues.Add("Missing meta: $($spec.Name).meta")
        continue
    }
    $metaText = [IO.File]::ReadAllText($metaPath)
    $requirePoint = if ($spec.ContainsKey('Point')) { $spec.Point } else { $true }
    if ($requirePoint -and $metaText -notmatch 'filterMode:\s*0') { $issues.Add("$($spec.Name).meta must use Point filter (filterMode: 0)") }
    if ($metaText -notmatch 'enableMipMap:\s*0') { $issues.Add("$($spec.Name).meta must disable mipmaps (enableMipMap: 0)") }
    if ($metaText -notmatch 'textureCompression:\s*0') { $issues.Add("$($spec.Name).meta must be uncompressed (textureCompression: 0)") }
    if ($metaText -match 'maxTextureSize:\s*(\d+)') {
        $maxSz = [int]$Matches[1]
        if ($maxSz -lt $spec.MinMax) { $issues.Add("$($spec.Name).meta maxTextureSize=$maxSz < required $($spec.MinMax)") }
    }
}

if ($issues.Count -gt 0) {
    $issues | ForEach-Object { Write-Output $_ }
    throw "Art quality gate failed with $($issues.Count) issue(s)."
}

[pscustomobject]@{
    result = 'passed'
    standard = 'ART-002 (R30)'
    concept_references = $refs.Count
    shaders_checked = $shaders.Count
    textures_checked = $expectedPngs.Count
    diorama_bytes_ok = $true
} | ConvertTo-Json
