# Build C# runner service

Write-Host "Building C# Runner Service..." -ForegroundColor Cyan

$runnerDir = "$PSScriptRoot\..\native\runner"
$outputDir = "$runnerDir\src\Runner.Service\bin\Release\net8.0-windows\win-x64\publish"

Push-Location $runnerDir

try {
    # Restore and build
    dotnet restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

    # Publish as single-file
    dotnet publish src\Runner.Service\Runner.Service.csproj `
        -c Release `
        -r win-x64 `
        /p:PublishSingleFile=true `
        /p:PublishReadyToRun=true `
        /p:IncludeNativeLibrariesForSelfExtract=true

    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

    Write-Host "`nRunner built successfully!" -ForegroundColor Green
    Write-Host "Output: $outputDir" -ForegroundColor Gray
}
catch {
    Write-Host "`nBuild failed: $_" -ForegroundColor Red
    exit 1
}
finally {
    Pop-Location
}
