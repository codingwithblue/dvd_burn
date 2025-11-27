# Build entire project (C# + Electron)

Write-Host "=== DVD Runner - Full Build ===" -ForegroundColor Cyan

# Build C# runner
Write-Host "`n[1/3] Building C# runner..." -ForegroundColor Yellow
& "$PSScriptRoot\build-native.ps1"
if ($LASTEXITCODE -ne 0) { exit 1 }

# Copy runner to Electron resources
Write-Host "`n[2/3] Copying runner to resources..." -ForegroundColor Yellow
$runnerSrc = "$PSScriptRoot\..\native\runner\src\Runner.Service\bin\Release\net8.0-windows\win-x64\publish"
$runnerDest = "$PSScriptRoot\..\apps\desktop\resources\runner"

if (Test-Path $runnerDest) {
    Remove-Item $runnerDest -Recurse -Force
}

Copy-Item -Path $runnerSrc -Destination $runnerDest -Recurse
Write-Host "Runner copied to: $runnerDest" -ForegroundColor Gray

# Build Electron app
Write-Host "`n[3/3] Building Electron app..." -ForegroundColor Yellow
Push-Location "$PSScriptRoot\.."

try {
    pnpm build
    if ($LASTEXITCODE -ne 0) { throw "pnpm build failed" }

    Write-Host "`n=== Build Complete! ===" -ForegroundColor Green
}
catch {
    Write-Host "`nBuild failed: $_" -ForegroundColor Red
    exit 1
}
finally {
    Pop-Location
}
