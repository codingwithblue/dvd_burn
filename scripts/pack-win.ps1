# Package Electron app for Windows

Write-Host "=== Packaging DVD Runner for Windows ===" -ForegroundColor Cyan

# Ensure build is done
Write-Host "`nRunning full build first..." -ForegroundColor Yellow
& "$PSScriptRoot\build-all.ps1"
if ($LASTEXITCODE -ne 0) { exit 1 }

# Package with electron-builder
Write-Host "`nPackaging with electron-builder..." -ForegroundColor Yellow
Push-Location "$PSScriptRoot\..\apps\desktop"

try {
    pnpm package
    if ($LASTEXITCODE -ne 0) { throw "electron-builder failed" }

    Write-Host "`n=== Package Complete! ===" -ForegroundColor Green
    Write-Host "Output: apps\desktop\build\" -ForegroundColor Gray
}
catch {
    Write-Host "`nPackaging failed: $_" -ForegroundColor Red
    exit 1
}
finally {
    Pop-Location
}
