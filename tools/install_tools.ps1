# STAEM_MAKER - indie game dev toolchain installer (Windows, winget)
# Run in an elevated PowerShell:
#   powershell -ExecutionPolicy Bypass -File .\install_tools.ps1
# Each package is checked with "winget show" first; unknown IDs are skipped, not guessed.

$ErrorActionPreference = "Continue"

if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
    Write-Host "[ERROR] winget not found. Install 'App Installer' from Microsoft Store first." -ForegroundColor Red
    exit 1
}

# Core = needed for development. Art/Audio = content tools. Edit the lists freely.
$packages = @(
    # --- Core ---
    @{ Id = "Git.Git";                     Group = "Core";  Note = "version control" },
    @{ Id = "Microsoft.VisualStudioCode";  Group = "Core";  Note = "code editor" },
    @{ Id = "OpenJS.NodeJS.LTS";           Group = "Core";  Note = "needed for godot-mcp / Electron" },
    @{ Id = "GodotEngine.GodotEngine";     Group = "Core";  Note = "game engine (path A)" },
    @{ Id = "Valve.Steam";                 Group = "Core";  Note = "Steam client for testing" },
    # --- Art ---
    @{ Id = "KDE.Krita";                   Group = "Art";   Note = "illustration / capsule art" },
    @{ Id = "BlenderFoundation.Blender";   Group = "Art";   Note = "3D / sprite rendering" },
    @{ Id = "Inkscape.Inkscape";           Group = "Art";   Note = "vector UI / icons" },
    # --- Audio ---
    @{ Id = "LMMS.LMMS";                   Group = "Audio"; Note = "music DAW" },
    @{ Id = "Audacity.Audacity";           Group = "Audio"; Note = "audio editing" }
)

$installed = @(); $skipped = @(); $failed = @()

foreach ($p in $packages) {
    Write-Host ""
    Write-Host "== [$($p.Group)] $($p.Id)  ($($p.Note))" -ForegroundColor Cyan
    winget show --id $p.Id -e --accept-source-agreements *> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[SKIP] ID not found in winget. Install manually." -ForegroundColor Yellow
        $skipped += $p.Id; continue
    }
    winget install --id $p.Id -e --silent --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -eq 0) { $installed += $p.Id } else { $failed += $p.Id }
}

Write-Host ""
Write-Host "================ SUMMARY ================" -ForegroundColor Green
Write-Host "Installed/up-to-date : $($installed -join ', ')"
Write-Host "Skipped (manual)     : $($skipped -join ', ')"
Write-Host "Failed (or already)  : $($failed -join ', ')"
Write-Host ""
Write-Host "Manual installs (not reliably on winget):"
Write-Host "  - Pixelorama            https://orama-interactive.itch.io/pixelorama"
Write-Host "  - LibreSprite           https://libresprite.github.io"
Write-Host "  - Bosca Ceoil Blue      https://yurisizov.itch.io/boscaceoil-blue (also free on Steam)"
Write-Host "  - ChipTone / jsfxr      browser tools, no install"
Write-Host "  - GodotSteam            Godot editor > AssetLib > search 'GodotSteam'"
Write-Host "  - godot-mcp (Claude)    claude mcp add godot -- npx @coding-solo/godot-mcp"
