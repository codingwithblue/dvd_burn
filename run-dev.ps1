# DVD Runner - Quick Development Run
# Run this after setup-dev.ps1 has been run at least once

Write-Host "=== DVD Runner - Quick Start ===" -ForegroundColor Cyan
Write-Host ""

# Kill any running runner processes
Write-Host "Cleaning up runner processes..." -ForegroundColor Yellow
Get-Process -Name "Runner.Service" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

# Build main process
Write-Host "Building main process..." -ForegroundColor Yellow
pnpm --filter desktop build:main
if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to build main process" -ForegroundColor Red
    exit 1
}

# Start dev
Write-Host ""
Write-Host "=== Starting Development Mode ===" -ForegroundColor Green
Write-Host "Vite: http://localhost:1333" -ForegroundColor Cyan
Write-Host ""

pnpm dev
