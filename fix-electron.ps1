# Fix corrupted Electron installation

Write-Host "=== Fixing Electron Installation ===" -ForegroundColor Cyan
Write-Host ""

# Step 1: Remove corrupted Electron from pnpm store
Write-Host "[1/3] Removing corrupted Electron from pnpm store..." -ForegroundColor Yellow
Remove-Item "node_modules\.pnpm\electron@28.3.3" -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Removed" -ForegroundColor Green

# Step 2: Clean pnpm store
Write-Host "`n[2/3] Cleaning pnpm store..." -ForegroundColor Yellow
pnpm store prune
Write-Host "Store cleaned" -ForegroundColor Green

# Step 3: Reinstall Electron
Write-Host "`n[3/3] Reinstalling Electron..." -ForegroundColor Yellow
Set-Location apps/desktop
pnpm install electron
if ($LASTEXITCODE -eq 0) {
    Write-Host "Electron reinstalled successfully" -ForegroundColor Green

    # Verify installation
    if (Test-Path "node_modules/electron/cli.js") {
        Write-Host "`n=== Success! Electron is now properly installed ===" -ForegroundColor Green
        Write-Host "You can now run: .\run-dev.ps1" -ForegroundColor Cyan
    } else {
        Write-Host "`nWarning: cli.js still missing. Try closing all Electron windows and run this script again." -ForegroundColor Yellow
    }
} else {
    Write-Host "Failed to reinstall Electron" -ForegroundColor Red
    Write-Host "Close any open Electron windows and try again" -ForegroundColor Yellow
}
