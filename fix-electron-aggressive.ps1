# Aggressive Electron fix - stops postinstall hooks temporarily

Write-Host "=== Aggressive Electron Fix ===" -ForegroundColor Cyan
Write-Host ""

# Step 1: Create .npmrc to skip problematic postinstall
Write-Host "[1/5] Configuring pnpm to skip postinstall hooks temporarily..." -ForegroundColor Yellow
$npmrcPath = "apps/desktop/.npmrc"
$originalContent = ""
if (Test-Path $npmrcPath) {
    $originalContent = Get-Content $npmrcPath -Raw
}
Set-Content $npmrcPath "ignore-scripts=true"
Write-Host "Configured" -ForegroundColor Green

# Step 2: Remove from node_modules
Write-Host "`n[2/5] Removing electron from node_modules..." -ForegroundColor Yellow
Remove-Item "apps/desktop/node_modules/electron" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "node_modules/.pnpm/electron@*" -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Removed (if not locked)" -ForegroundColor Green

# Step 3: Install Electron without scripts
Write-Host "`n[3/5] Installing Electron (without postinstall)..." -ForegroundColor Yellow
Set-Location apps/desktop
pnpm install electron
Set-Location ../..
Write-Host "Installed" -ForegroundColor Green

# Step 4: Restore .npmrc
Write-Host "`n[4/5] Restoring original .npmrc..." -ForegroundColor Yellow
if ($originalContent) {
    Set-Content $npmrcPath $originalContent
} else {
    Remove-Item $npmrcPath -ErrorAction SilentlyContinue
}
Write-Host "Restored" -ForegroundColor Green

# Step 5: Manually run electron install
Write-Host "`n[5/5] Running Electron postinstall manually..." -ForegroundColor Yellow
Set-Location apps/desktop
$electronPath = "node_modules/electron"
if (Test-Path "$electronPath/install.js") {
    node "$electronPath/install.js"
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Electron postinstall completed" -ForegroundColor Green
    }
}
Set-Location ../..

# Verify
Write-Host "`nVerifying installation..." -ForegroundColor Yellow
if (Test-Path "apps/desktop/node_modules/electron/cli.js") {
    Write-Host "`n=== Success! Electron is properly installed ===" -ForegroundColor Green
    Write-Host "Run: .\run-dev.ps1" -ForegroundColor Cyan
} else {
    Write-Host "`n=== Electron still incomplete ===" -ForegroundColor Red
    Write-Host "Please:" -ForegroundColor Yellow
    Write-Host "1. Close ALL Electron windows (including other apps)" -ForegroundColor Yellow
    Write-Host "2. Wait 5 seconds" -ForegroundColor Yellow
    Write-Host "3. Run this command:" -ForegroundColor Yellow
    Write-Host "   cd apps/desktop; rm -rf node_modules/electron; pnpm install electron; cd ../.." -ForegroundColor Cyan
}
