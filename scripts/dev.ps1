# Development mode launcher

Write-Host "=== Starting DVD Runner in Development Mode ===" -ForegroundColor Cyan

# Check if runner is built
$runnerExe = "$PSScriptRoot\..\native\runner\src\Runner.Service\bin\Release\net8.0-windows\win-x64\publish\Runner.Service.exe"

if (-not (Test-Path $runnerExe)) {
    Write-Host "`nRunner not built. Building now..." -ForegroundColor Yellow
    & "$PSScriptRoot\build-native.ps1"
    if ($LASTEXITCODE -ne 0) { exit 1 }

    # Run postinstall to copy runner
    Write-Host "`nRunning postinstall..." -ForegroundColor Yellow
    Push-Location "$PSScriptRoot\..\apps\desktop"
    pnpm postinstall
    Pop-Location
}

# Start development mode
Write-Host "`nStarting development mode..." -ForegroundColor Green
Push-Location "$PSScriptRoot\.."

try {
    pnpm dev
}
finally {
    Pop-Location
}
