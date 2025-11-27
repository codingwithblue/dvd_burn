# DVD Runner - Simple Dev Run (works even if Electron is corrupted)

Write-Host "=== DVD Runner - Simple Start ===" -ForegroundColor Cyan
Write-Host ""

# Kill runner processes
Write-Host "Cleaning up runner processes..." -ForegroundColor Yellow
Get-Process -Name "Runner.Service" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

# Build C# runner if needed
if (!(Test-Path "apps/desktop/resources/runner/Runner.Service.exe")) {
    Write-Host "Building C# runner..." -ForegroundColor Yellow
    & "$PSScriptRoot\scripts\build-native.ps1"

    $runnerSrc = "$PSScriptRoot\native\runner\src\Runner.Service\bin\Release\net8.0-windows\win-x64\publish"
    $runnerDest = "$PSScriptRoot\apps\desktop\resources\runner"

    if (Test-Path $runnerDest) {
        Remove-Item $runnerDest -Recurse -Force
    }
    Copy-Item -Path $runnerSrc -Destination $runnerDest -Recurse
}

# Build shared
Write-Host "Building shared package..." -ForegroundColor Yellow
pnpm --filter @dvd-runner/shared build | Out-Null

# Build main (skip if types are missing)
Write-Host "Building main process..." -ForegroundColor Yellow
Set-Location apps/desktop
$buildOutput = pnpm build:main 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host "TypeScript build failed (Electron types missing), using existing build..." -ForegroundColor Yellow
}
Set-Location ../..

# Start Vite
Write-Host "`nStarting Vite on port 1333..." -ForegroundColor Yellow
Set-Location apps/desktop
Start-Process powershell -ArgumentList "-NoExit", "-Command", "pnpm vite --port 1333"
Start-Sleep -Seconds 2

# Start Electron (try local first, then global)
Write-Host "Starting Electron..." -ForegroundColor Yellow
$env:NODE_ENV = "development"
$env:VITE_DEV_SERVER_URL = "http://localhost:1333"

if (Test-Path "node_modules/electron/cli.js") {
    node node_modules/electron/cli.js .
} else {
    Write-Host "Using global/pnpm Electron..." -ForegroundColor Yellow
    pnpm exec electron .
}
