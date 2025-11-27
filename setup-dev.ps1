# DVD Runner - Complete Development Setup Script
# This script sets up everything needed for development

Write-Host "=== DVD Runner - Development Setup ===" -ForegroundColor Cyan
Write-Host ""

# Step 0: Kill only our runner processes (not other Electron apps)
Write-Host "[0/7] Cleaning up runner processes..." -ForegroundColor Yellow
Get-Process -Name "Runner.Service" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Write-Host "Runner processes cleaned up" -ForegroundColor Green

# Step 1: Ensure dependencies are installed (skip if already present)
Write-Host "`n[1/7] Checking dependencies..." -ForegroundColor Yellow
if (!(Test-Path "node_modules") -or !(Test-Path "apps/desktop/node_modules/electron")) {
    pnpm install
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Failed to install dependencies" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host "Dependencies already installed, skipping" -ForegroundColor Green
}

# Step 2: Build C# runner
Write-Host "`n[2/7] Building C# runner service..." -ForegroundColor Yellow
& "$PSScriptRoot\scripts\build-native.ps1"
if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to build C# runner" -ForegroundColor Red
    exit 1
}

# Step 3: Copy runner to Electron resources
Write-Host "`n[3/7] Copying runner to Electron resources..." -ForegroundColor Yellow
$runnerSrc = "$PSScriptRoot\native\runner\src\Runner.Service\bin\Release\net8.0-windows\win-x64\publish"
$runnerDestProject = "$PSScriptRoot\apps\desktop\resources\runner"
$runnerDestDist = "$PSScriptRoot\apps\desktop\dist\resources\runner"

# Remove old copies
if (Test-Path $runnerDestProject) {
    Remove-Item $runnerDestProject -Recurse -Force
}
if (Test-Path $runnerDestDist) {
    Remove-Item $runnerDestDist -Recurse -Force
}

if (Test-Path $runnerSrc) {
    # Copy to both project resources and dist resources
    Copy-Item -Path $runnerSrc -Destination $runnerDestProject -Recurse
    Copy-Item -Path $runnerSrc -Destination $runnerDestDist -Recurse
    Write-Host "Runner copied to project and dist resources" -ForegroundColor Green
} else {
    Write-Host "Runner build output not found at: $runnerSrc" -ForegroundColor Red
    exit 1
}

# Step 4: Build shared package
Write-Host "`n[4/7] Building shared package..." -ForegroundColor Yellow
pnpm --filter @dvd-runner/shared build
if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to build shared package" -ForegroundColor Red
    exit 1
}

# Step 5: Build Electron main process
Write-Host "`n[5/7] Building Electron main process..." -ForegroundColor Yellow
pnpm --filter desktop build:main
if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to build main process" -ForegroundColor Red
    exit 1
}

# Step 6: Build renderer (Vite will handle in dev mode, but ensure clean state)
Write-Host "`n[6/7] Preparing renderer..." -ForegroundColor Yellow
if (Test-Path "$PSScriptRoot\apps\desktop\dist\renderer") {
    Remove-Item "$PSScriptRoot\apps\desktop\dist\renderer" -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "Renderer prepared" -ForegroundColor Green

# Step 7: Start development mode
Write-Host "`n[7/7] Starting development mode..." -ForegroundColor Yellow
Write-Host ""
Write-Host "=== Setup Complete! ===" -ForegroundColor Green
Write-Host "Starting Electron + Vite on port 1333..." -ForegroundColor Cyan
Write-Host ""

Set-Location apps/desktop
pnpm dev
