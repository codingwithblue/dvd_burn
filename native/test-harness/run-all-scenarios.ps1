# ProcessHarness Scenario Test Matrix Runner
# Exercises all extended test scenarios across x64 and x86 builds

param(
    [switch]$x64Only,
    [switch]$x86Only,
    [string]$SingleScenario = ""
)

$ErrorActionPreference = "Continue"

Write-Host "=== ProcessHarness Scenario Test Matrix ===" -ForegroundColor Cyan
Write-Host ""

# Paths to built harnesses
$h64 = ".\bin\publish\x64\ProcessHarness.exe"
$h86 = ".\bin\publish\x86\ProcessHarness.exe"

# Verify builds exist
if (-not (Test-Path $h64)) {
    Write-Host "ERROR: x64 build not found at $h64" -ForegroundColor Red
    Write-Host "Run: dotnet publish -c Release -r win-x64 -o bin/publish/x64" -ForegroundColor Yellow
    exit 1
}

if (-not (Test-Path $h86)) {
    Write-Host "WARNING: x86 build not found at $h86" -ForegroundColor Yellow
    Write-Host "Run: dotnet publish -c Release -r win-x86 -o bin/publish/x86" -ForegroundColor Yellow
    if (-not $x64Only) { exit 1 }
}

# All available scenarios
$allScenarios = @(
    "wow64",
    "gui",
    "detached",
    "new-console",
    "breakaway",
    "spinner",
    "loud",
    "binary-stdout",
    "long-args",
    "nested"
)

# Select scenarios to run
$scenariosToRun = if ($SingleScenario) { @($SingleScenario) } else { $allScenarios }

# Track results
$results = @()

function Run-Scenario {
    param(
        [string]$Exe,
        [string]$Scenario,
        [string]$Arch
    )

    Write-Host "`n-----------------------------------------------------------" -ForegroundColor Gray
    Write-Host "Running: $Arch - $Scenario" -ForegroundColor Yellow
    Write-Host "-----------------------------------------------------------" -ForegroundColor Gray

    $sw = [System.Diagnostics.Stopwatch]::StartNew()

    try {
        $process = Start-Process `
            -FilePath $Exe `
            -ArgumentList "--scenario $Scenario" `
            -NoNewWindow `
            -Wait `
            -PassThru

        $sw.Stop()

        $status = if ($process.ExitCode -eq 0) { "PASS" } else { "FAIL" }
        $color = if ($status -eq "PASS") { "Green" } else { "Red" }

        Write-Host "`n[$status] $Arch - $Scenario (Exit: $($process.ExitCode), Time: $($sw.Elapsed.TotalSeconds)s)" -ForegroundColor $color

        return @{
            Arch = $Arch
            Scenario = $Scenario
            Status = $status
            ExitCode = $process.ExitCode
            Duration = $sw.Elapsed.TotalSeconds
        }
    }
    catch {
        $sw.Stop()
        Write-Host "`n[ERROR] $Arch - $Scenario failed: $_" -ForegroundColor Red

        return @{
            Arch = $Arch
            Scenario = $Scenario
            Status = "ERROR"
            ExitCode = -1
            Duration = $sw.Elapsed.TotalSeconds
            Error = $_.Exception.Message
        }
    }
}

# Run x64 scenarios
if (-not $x86Only) {
    Write-Host "`n===============================================" -ForegroundColor Cyan
    Write-Host " x64 Build - All Scenarios" -ForegroundColor Cyan
    Write-Host "===============================================" -ForegroundColor Cyan

    foreach ($scenario in $scenariosToRun) {
        $result = Run-Scenario -Exe $h64 -Scenario $scenario -Arch "x64"
        $results += $result
    }
}

# Run x86 scenarios (subset - sanity checks)
if (-not $x64Only -and (Test-Path $h86)) {
    Write-Host "`n===============================================" -ForegroundColor Cyan
    Write-Host " x86 Build - Sanity Checks" -ForegroundColor Cyan
    Write-Host "===============================================" -ForegroundColor Cyan

    # Run subset of scenarios for x86 (avoid duplicating long tests)
    $x86Scenarios = @("spinner", "loud", "binary-stdout", "long-args")

    foreach ($scenario in $x86Scenarios) {
        if ($SingleScenario -and $scenario -ne $SingleScenario) { continue }

        $result = Run-Scenario -Exe $h86 -Scenario $scenario -Arch "x86"
        $results += $result
    }
}

# Summary Report
Write-Host "`n===============================================" -ForegroundColor Cyan
Write-Host " Test Results Summary" -ForegroundColor Cyan
Write-Host "===============================================" -ForegroundColor Cyan

$passCount = ($results | Where-Object { $_.Status -eq "PASS" }).Count
$failCount = ($results | Where-Object { $_.Status -eq "FAIL" }).Count
$errorCount = ($results | Where-Object { $_.Status -eq "ERROR" }).Count
$totalCount = $results.Count

Write-Host "`nTotal Tests: $totalCount" -ForegroundColor White
Write-Host "  PASS:  $passCount" -ForegroundColor Green
Write-Host "  FAIL:  $failCount" -ForegroundColor $(if ($failCount -gt 0) { "Red" } else { "Gray" })
Write-Host "  ERROR: $errorCount" -ForegroundColor $(if ($errorCount -gt 0) { "Red" } else { "Gray" })

# Detailed results table
Write-Host "`nDetailed Results:" -ForegroundColor White
Write-Host ("=" * 80) -ForegroundColor Gray
Write-Host ("{0,-6} {1,-20} {2,-8} {3,8} {4,10}" -f "Arch", "Scenario", "Status", "ExitCode", "Duration(s)") -ForegroundColor Cyan
Write-Host ("-" * 80) -ForegroundColor Gray

foreach ($result in $results) {
    $color = switch ($result.Status) {
        "PASS" { "Green" }
        "FAIL" { "Red" }
        "ERROR" { "Magenta" }
    }

    Write-Host ("{0,-6} {1,-20} {2,-8} {3,8} {4,10:F2}" -f `
        $result.Arch, `
        $result.Scenario, `
        $result.Status, `
        $result.ExitCode, `
        $result.Duration) -ForegroundColor $color

    if ($result.Error) {
        Write-Host "       Error: $($result.Error)" -ForegroundColor Red
    }
}

Write-Host ("=" * 80) -ForegroundColor Gray

# Exit with failure code if any tests failed
if ($failCount -gt 0 -or $errorCount -gt 0) {
    Write-Host "`nSOME TESTS FAILED!" -ForegroundColor Red
    exit 1
}
else {
    Write-Host "`nALL TESTS PASSED!" -ForegroundColor Green
    exit 0
}
