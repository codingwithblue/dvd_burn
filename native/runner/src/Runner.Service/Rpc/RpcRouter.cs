using System.Text.Json;
using Microsoft.Extensions.Logging;
using Runner.Service.Process;
using Runner.Service.Drives;
using Runner.Service.MakeMkv;

namespace Runner.Service.Rpc;

/// <summary>
/// Routes JSON-RPC method calls to appropriate handlers
/// </summary>
public sealed class RpcRouter
{
    private readonly ILogger<RpcRouter> _logger;
    private readonly RunnerManager _runnerManager;
    private readonly DriveInventory _driveInventory;
    private readonly DriveEject _driveEject;
    private readonly DriveDiagnostics _driveDiagnostics;
    private readonly MakeMkvOrchestrator _makemkvOrchestrator;
    private readonly DuplicateDetector _duplicateDetector;

    public RpcRouter(
        ILogger<RpcRouter> logger,
        RunnerManager runnerManager,
        DriveInventory driveInventory,
        DriveEject driveEject,
        DriveDiagnostics driveDiagnostics,
        MakeMkvOrchestrator makemkvOrchestrator,
        DuplicateDetector duplicateDetector)
    {
        _logger = logger;
        _runnerManager = runnerManager;
        _driveInventory = driveInventory;
        _driveEject = driveEject;
        _driveDiagnostics = driveDiagnostics;
        _makemkvOrchestrator = makemkvOrchestrator;
        _duplicateDetector = duplicateDetector;
    }

    public async Task<object?> RouteAsync(string method, JsonElement parameters, CancellationToken ct)
    {
        _logger.LogInformation("Routing RPC call: {Method}", method);

        try
        {
            return method switch
            {
                "Runner.Start" => await HandleStartAsync(parameters, ct),
                "Runner.KillTree" => await HandleKillTreeAsync(parameters, ct),
                "Runner.ResizePty" => await HandleResizePtyAsync(parameters, ct),
                "Runner.ListRuns" => await HandleListRunsAsync(ct),
                "Runner.GetProcessTree" => await HandleGetProcessTreeAsync(parameters, ct),
                "Logs.GetRange" => await HandleGetRangeAsync(parameters, ct),
                "Logs.Subscribe" => HandleSubscribe(),
                "Diagnostics.Invoke" => await HandleDiagnosticInvokeAsync(parameters, ct),
                "Drives.Inventory" => await HandleDrivesInventoryAsync(ct),
                "Drives.Eject" => await HandleDrivesEjectAsync(parameters, ct),
                "Drives.Diagnostics" => HandleDrivesDiagnosticsAsync(parameters, ct),
                "MakeMkv.StartRip" => await HandleMakeMkvStartRipAsync(parameters, ct),
                "MakeMkv.CheckDuplicate" => HandleMakeMkvCheckDuplicate(parameters),
                _ => throw new InvalidOperationException($"Unknown RPC method: {method}")
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling RPC method {Method}", method);
            throw;
        }
    }

    private async Task<StartResponse> HandleStartAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<StartRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid StartRequest");

        var result = await _runnerManager.StartProcessAsync(request, ct);
        return result;
    }

    private async Task<KillTreeResponse> HandleKillTreeAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<KillTreeRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid KillTreeRequest");

        var result = await _runnerManager.KillTreeAsync(request, ct);
        return result;
    }

    private Task<ResizePtyResponse> HandleResizePtyAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<ResizePtyRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid ResizePtyRequest");

        // TODO: Implement PTY resize
        return Task.FromResult(new ResizePtyResponse { Ok = true });
    }

    private Task<ListRunsResponse> HandleListRunsAsync(CancellationToken ct)
    {
        var runs = _runnerManager.ListRuns();
        return Task.FromResult(new ListRunsResponse { Runs = runs });
    }

    private Task<GetRangeResponse> HandleGetRangeAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<GetRangeRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid GetRangeRequest");

        var logs = _runnerManager.GetLogs(request.RunId, request.FromSeq, request.ToSeq);

        return Task.FromResult(new GetRangeResponse { Lines = logs });
    }

    private SubscribeResponse HandleSubscribe()
    {
        // Client should connect to the stream pipe to receive events
        _logger.LogInformation("Client subscribed to event stream");
        return new SubscribeResponse { Ok = true, StreamPipe = "DvdrRunnerStream" };
    }

    private Task<GetProcessTreeResponse> HandleGetProcessTreeAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<GetProcessTreeRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid GetProcessTreeRequest");

        var tree = _runnerManager.GetProcessTree(request.RunId);

        var nodes = tree.Select(node => new ProcessTreeNodeDto
        {
            Pid = node.Pid,
            ParentPid = node.ParentPid,
            ImageFileName = node.ImageFileName,
            StartTime = node.StartTime.ToString("O"),
            EndTime = node.EndTime?.ToString("O"),
            IsHung = node.IsHung
        }).ToArray();

        return Task.FromResult(new GetProcessTreeResponse { Nodes = nodes });
    }

    private Task<DiagnosticInvokeResponse> HandleDiagnosticInvokeAsync(JsonElement parameters, CancellationToken ct)
    {
        // TODO: Implement diagnostics
        return Task.FromResult(new DiagnosticInvokeResponse { Status = "ok" });
    }

    private Task<DrivesInventoryResponse> HandleDrivesInventoryAsync(CancellationToken ct)
    {
        _logger.LogInformation("=== RPC: Drives.Inventory START ===");

        var drives = _driveInventory.GetDrives();

        _logger.LogInformation("GetDrives() returned {Count} drives, building DTOs with diagnostics...", drives.Length);

        var driveDtos = drives.Select(d =>
        {
            // Get diagnostics for this drive
            DriveDiagnosticInfo? diagnostics = null;
            if (!string.IsNullOrEmpty(d.Letter))
            {
                try
                {
                    diagnostics = _driveDiagnostics.GetDriveDiagnostics(d.Letter);
                    if (!diagnostics.IsHealthy)
                    {
                        _logger.LogWarning("Drive {Letter} health warning: {Warning}", d.Letter, diagnostics.WarningMessage);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to get diagnostics for drive {Letter}", d.Letter);
                }
            }

            return new DriveDto
            {
                Letter = d.Letter,
                Name = d.Name,
                PnpId = d.PnpId,
                MediaLoaded = d.MediaLoaded,
                MediaPresent = d.MediaPresent,
                VolumeMounted = d.VolumeMounted,
                TrayOpen = d.TrayOpen,
                DevicePath = d.DevicePath,
                FileSystem = d.FileSystem,
                Label = d.Label,
                SizeGB = d.SizeGB,
                FreeGB = d.FreeGB,
                Status = d.Status,
                Epoch = d.Epoch,
                IsHealthy = diagnostics?.IsHealthy,
                WarningMessage = diagnostics?.WarningMessage,
                TransferMode = diagnostics?.TransferModeCurrent,
                IsPioMode = diagnostics?.IsUsingPioMode,
                EstimatedSpeedMBps = diagnostics?.GetEstimatedRipSpeedMBps()
            };
        }).ToArray();

        _logger.LogInformation("=== RPC: Drives.Inventory END - Returning {Count} drives ===", driveDtos.Length);

        return Task.FromResult(new DrivesInventoryResponse { Drives = driveDtos });
    }

    private Task<DrivesEjectResponse> HandleDrivesEjectAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<DrivesEjectRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid DrivesEjectRequest");

        var ejectResult = _driveEject.Eject(request.Drive);

        if (!ejectResult.Success)
        {
            return Task.FromResult(new DrivesEjectResponse
            {
                Ok = false,
                Error = ejectResult.Error,
                TrayOpen = false,
                MediaPresent = false,
                VolumeMounted = false
            });
        }

        // Verify eject
        var verifyResult = _driveEject.Verify(request.Drive);

        return Task.FromResult(new DrivesEjectResponse
        {
            Ok = true,
            TrayOpen = verifyResult.TrayOpen,
            MediaPresent = verifyResult.MediaPresent,
            VolumeMounted = verifyResult.VolumeMounted
        });
    }

    private async Task<MakeMkvStartRipResponse> HandleMakeMkvStartRipAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<MakeMkvStartRipRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid MakeMkvStartRipRequest");

        var ripRequest = new MakeMkvRipRequest
        {
            RunId = request.RunId,
            Drive = request.Drive,
            Destination = request.Destination,
            MinLengthSeconds = request.MinLengthSeconds,
            Mode = request.Mode,
            MakeMkvPath = request.MakemkvPath
        };

        var result = await _makemkvOrchestrator.StartRipAsync(ripRequest, ct);

        return new MakeMkvStartRipResponse
        {
            Ok = result.Success,
            RunId = result.RunId,
            Pid = result.Pid,
            Mode = result.Mode,
            Error = result.Error,
            DiagnosticWarning = result.DiagnosticWarning
        };
    }

    private MakeMkvCheckDuplicateResponse HandleMakeMkvCheckDuplicate(JsonElement parameters)
    {
        var request = JsonSerializer.Deserialize<MakeMkvCheckDuplicateRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid MakeMkvCheckDuplicateRequest");

        var result = _duplicateDetector.CheckForDuplicates(request.BaseRipFolder, request.DiscLabel);

        return new MakeMkvCheckDuplicateResponse
        {
            IsDuplicate = result.IsDuplicate,
            DestinationPath = result.DestinationPath,
            NextIndex = result.NextIndex,
            ExistingMkvCount = result.ExistingMkvCount,
            ExistingPath = result.ExistingPath
        };
    }

    private Task<DrivesDiagnosticsResponse> HandleDrivesDiagnosticsAsync(JsonElement parameters, CancellationToken ct)
    {
        var request = JsonSerializer.Deserialize<DrivesDiagnosticsRequest>(parameters.GetRawText())
            ?? throw new ArgumentException("Invalid DrivesDiagnosticsRequest");

        var diagnostics = _driveDiagnostics.GetDriveDiagnostics(request.Drive);

        return Task.FromResult(new DrivesDiagnosticsResponse
        {
            DriveLetter = diagnostics.DriveLetter,
            IsHealthy = diagnostics.IsHealthy,
            WarningMessage = diagnostics.WarningMessage,
            TransferMode = diagnostics.TransferMode,
            TransferModeCurrent = diagnostics.TransferModeCurrent,
            IsUsingPioMode = diagnostics.IsUsingPioMode,
            IdeChannelNumber = diagnostics.IdeChannelNumber,
            ControllerName = diagnostics.ControllerName,
            MaxReadSpeedKBps = diagnostics.MaxReadSpeedKBps,
            MaxWriteSpeedKBps = diagnostics.MaxWriteSpeedKBps,
            ErrorRate = diagnostics.ErrorRate,
            EstimatedRipSpeedMBps = diagnostics.GetEstimatedRipSpeedMBps(),
            EstimatedFullDiscRipMinutes = diagnostics.GetEstimatedFullDiscRipMinutes()
        });
    }
}
