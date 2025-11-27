using Microsoft.Extensions.Logging;
using Runner.Service.Process;
using Runner.Service.Rpc;
using Runner.Service.Drives;

namespace Runner.Service.MakeMkv;

/// <summary>
/// Orchestrates MakeMKV ripping process
/// Spawns makemkvcon.exe via existing ProcessRunner infrastructure
/// Parses PRGV progress lines and emits events
/// </summary>
public sealed class MakeMkvOrchestrator
{
    private readonly ILogger<MakeMkvOrchestrator> _logger;
    private readonly RunnerManager _runnerManager;
    private readonly DriveDiagnostics _driveDiagnostics;

    public MakeMkvOrchestrator(
        ILogger<MakeMkvOrchestrator> logger,
        RunnerManager runnerManager,
        DriveDiagnostics driveDiagnostics)
    {
        _logger = logger;
        _runnerManager = runnerManager;
        _driveDiagnostics = driveDiagnostics;
    }

    /// <summary>
    /// Start a MakeMKV rip operation
    /// </summary>
    /// <param name="request">Rip request parameters</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Rip result with runId and PID</returns>
    public async Task<MakeMkvRipResult> StartRipAsync(MakeMkvRipRequest request, CancellationToken ct)
    {
        // PRE-FLIGHT CHECK: Diagnose drive performance before starting
        _logger.LogInformation("Running pre-flight diagnostics for drive {Drive}", request.Drive);
        var diagnostics = _driveDiagnostics.GetDriveDiagnostics(request.Drive);

        if (!diagnostics.IsHealthy)
        {
            _logger.LogWarning("Drive {Drive} health check failed: {Warning}", request.Drive, diagnostics.WarningMessage);

            // Log detailed diagnostics
            if (diagnostics.IsUsingPioMode)
            {
                _logger.LogError(
                    "CRITICAL: Drive {Drive} is in PIO mode ({Mode}). " +
                    "Expected rip time: ~{EstTime:F0} minutes (vs normal ~20 minutes). " +
                    "SOLUTION: Reboot Windows or reinstall IDE channel driver in Device Manager.",
                    request.Drive,
                    diagnostics.TransferModeCurrent,
                    diagnostics.GetEstimatedFullDiscRipMinutes() ?? 300
                );
            }

            // Still allow the rip to proceed, but warn the user via the result
            return new MakeMkvRipResult
            {
                Success = false,
                Error = diagnostics.WarningMessage ?? "Drive health check failed",
                DiagnosticWarning = diagnostics.WarningMessage
            };
        }

        _logger.LogInformation(
            "Drive {Drive} passed health check. Estimated speed: {Speed:F1} MB/s, " +
            "estimated full disc rip: ~{Time:F0} minutes",
            request.Drive,
            diagnostics.GetEstimatedRipSpeedMBps() ?? 11.0,
            diagnostics.GetEstimatedFullDiscRipMinutes() ?? 20
        );

        // Validate makemkvcon path
        if (string.IsNullOrEmpty(request.MakeMkvPath) || !File.Exists(request.MakeMkvPath))
        {
            var error = $"MakeMKV executable not found: {request.MakeMkvPath}";
            _logger.LogError(error);
            return new MakeMkvRipResult
            {
                Success = false,
                Error = error
            };
        }

        // Validate destination
        if (string.IsNullOrEmpty(request.Destination))
        {
            return new MakeMkvRipResult
            {
                Success = false,
                Error = "Destination path is required"
            };
        }

        // Ensure destination exists
        try
        {
            Directory.CreateDirectory(request.Destination);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create destination directory: {Dest}", request.Destination);
            return new MakeMkvRipResult
            {
                Success = false,
                Error = $"Failed to create destination: {ex.Message}"
            };
        }

        // Build arguments
        // Check if we're using ProcessHarness (which handles MakeMKV internally)
        var isProcessHarness = request.MakeMkvPath.Contains("ProcessHarness", StringComparison.OrdinalIgnoreCase);

        string[] args;
        if (isProcessHarness)
        {
            // ProcessHarness mode: just pass --makemkv flag
            args = new[] { "--makemkv" };
            _logger.LogInformation("Using ProcessHarness wrapper for MakeMKV test");
        }
        else
        {
            // Direct MakeMKV mode: build full command args
            args = MakeMkvCommandBuilder.BuildRipArgs(
                request.Drive,
                request.Destination,
                request.MinLengthSeconds
            );
        }

        var commandLine = $"{request.MakeMkvPath} {string.Join(" ", args)}";
        _logger.LogInformation("Starting MakeMKV rip: {CommandLine}", commandLine);

        // Determine mode
        var mode = request.Mode?.ToLowerInvariant() ?? "auto";
        if (mode == "auto")
        {
            // Prefer ConPTY for progress output
            mode = "conpty";
        }

        try
        {
            // Use RunnerManager to start the process (this will handle logging, process tree, etc.)
            // Note: RunnerManager generates its own runId, so we can't use the requested one
            var startRequest = new StartRequest
            {
                Exe = request.MakeMkvPath,
                Args = args,
                Cwd = request.Destination,
                Env = null,
                Mode = mode
            };

            var response = await _runnerManager.StartProcessAsync(startRequest, ct);

            _logger.LogInformation("MakeMKV process started: PID {Pid}, RunId {RunId}", response.Pid, response.RunId);

            // TODO: Subscribe to logs to parse PRGV progress
            // This would require getting the runner instance from RunnerManager

            return new MakeMkvRipResult
            {
                Success = true,
                RunId = response.RunId,  // Use the RunId generated by RunnerManager
                Pid = response.Pid,
                Mode = response.Mode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start MakeMKV process");
            return new MakeMkvRipResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    // Progress parsing can be added later by subscribing to the log stream
    // For now, RunnerManager handles all process lifecycle and logging
}

/// <summary>
/// MakeMKV rip request
/// </summary>
public sealed class MakeMkvRipRequest
{
    public required string RunId { get; init; }
    public required string Drive { get; init; }
    public required string Destination { get; init; }
    public int MinLengthSeconds { get; init; } = 1200;
    public string? Mode { get; init; }  // auto, conpty, pipes
    public string MakeMkvPath { get; init; } = @"C:\Program Files (x86)\MakeMKV\makemkvcon.exe";
}

/// <summary>
/// MakeMKV rip result
/// </summary>
public sealed class MakeMkvRipResult
{
    public bool Success { get; set; }
    public string? RunId { get; set; }
    public int Pid { get; set; }
    public string? Mode { get; set; }
    public string? Error { get; set; }
    public string? DiagnosticWarning { get; set; }
}
