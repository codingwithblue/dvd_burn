using System.Text.Json.Serialization;

namespace Runner.Service.Rpc;

// RPC request/response DTOs matching the TypeScript schemas

#region Runner.Start

public sealed record StartRequest
{
    [JsonPropertyName("exe")]
    public required string Exe { get; init; }

    [JsonPropertyName("args")]
    public string[] Args { get; init; } = Array.Empty<string>();

    [JsonPropertyName("cwd")]
    public string? Cwd { get; init; }

    [JsonPropertyName("env")]
    public Dictionary<string, string>? Env { get; init; }

    [JsonPropertyName("mode")]
    public string Mode { get; init; } = "auto";

    [JsonPropertyName("timeLimits")]
    public TimeLimits? TimeLimits { get; init; }
}

public sealed record TimeLimits
{
    [JsonPropertyName("graceMs")]
    public int GraceMs { get; init; } = 5000;

    [JsonPropertyName("killMs")]
    public int KillMs { get; init; } = 15000;
}

public sealed record StartResponse
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("pid")]
    public required int Pid { get; init; }

    [JsonPropertyName("mode")]
    public required string Mode { get; init; }
}

#endregion

#region Runner.KillTree

public sealed record KillTreeRequest
{
    [JsonPropertyName("runId")]
    public string? RunId { get; init; }

    [JsonPropertyName("pid")]
    public int? Pid { get; init; }
}

public sealed record KillTreeResponse
{
    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }

    [JsonPropertyName("killedPids")]
    public int[]? KilledPids { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}

#endregion

#region Runner.ResizePty

public sealed record ResizePtyRequest
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("cols")]
    public required int Cols { get; init; }

    [JsonPropertyName("rows")]
    public required int Rows { get; init; }
}

public sealed record ResizePtyResponse
{
    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }
}

#endregion

#region Runner.ListRuns

public sealed record ListRunsResponse
{
    [JsonPropertyName("runs")]
    public required RunInfo[] Runs { get; init; }
}

public sealed record RunInfo
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("rootPid")]
    public required int RootPid { get; init; }

    [JsonPropertyName("exe")]
    public required string Exe { get; init; }

    [JsonPropertyName("startTs")]
    public required string StartTs { get; init; }

    [JsonPropertyName("endTs")]
    public string? EndTs { get; init; }

    [JsonPropertyName("mode")]
    public required string Mode { get; init; }

    [JsonPropertyName("exitCode")]
    public int? ExitCode { get; init; }
}

#endregion

#region Logs.GetRange

public sealed record GetRangeRequest
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("pid")]
    public int? Pid { get; init; }

    [JsonPropertyName("fromSeq")]
    public required int FromSeq { get; init; }

    [JsonPropertyName("toSeq")]
    public required int ToSeq { get; init; }
}

public sealed record GetRangeResponse
{
    [JsonPropertyName("lines")]
    public required object[] Lines { get; init; }
}

#endregion

#region Logs.Subscribe

public sealed record SubscribeResponse
{
    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }

    [JsonPropertyName("streamPipe")]
    public string StreamPipe { get; init; } = "DvdrRunnerStream";
}

#endregion

#region Diagnostics.Invoke

public sealed record DiagnosticInvokeRequest
{
    [JsonPropertyName("action")]
    public required string Action { get; init; }

    [JsonPropertyName("pid")]
    public required int Pid { get; init; }

    [JsonPropertyName("params")]
    public Dictionary<string, object>? Params { get; init; }
}

public sealed record DiagnosticInvokeResponse
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("data")]
    public object? Data { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}

#endregion

#region Runner.GetProcessTree

public sealed record GetProcessTreeRequest
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }
}

public sealed record GetProcessTreeResponse
{
    [JsonPropertyName("nodes")]
    public required ProcessTreeNodeDto[] Nodes { get; init; }
}

public sealed record ProcessTreeNodeDto
{
    [JsonPropertyName("pid")]
    public required int Pid { get; init; }

    [JsonPropertyName("parentPid")]
    public required int ParentPid { get; init; }

    [JsonPropertyName("imageFileName")]
    public required string ImageFileName { get; init; }

    [JsonPropertyName("startTime")]
    public required string StartTime { get; init; }

    [JsonPropertyName("endTime")]
    public string? EndTime { get; init; }

    [JsonPropertyName("isHung")]
    public bool IsHung { get; init; }
}

#endregion

#region Events

public abstract record BaseEvent
{
    [JsonPropertyName("ts")]
    public required string Ts { get; init; }

    [JsonPropertyName("type")]
    public required string Type { get; init; }

    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("pid")]
    public required int Pid { get; init; }

    [JsonPropertyName("level")]
    public required string Level { get; init; }

    [JsonPropertyName("msg")]
    public required string Msg { get; init; }
}

public sealed record LogLineEvent : BaseEvent
{
    [JsonPropertyName("stream")]
    public required string Stream { get; init; }

    [JsonPropertyName("bytes")]
    public required int Bytes { get; init; }

    [JsonPropertyName("seq")]
    public required int Seq { get; init; }
}

public sealed record ProcStartEvent : BaseEvent
{
    [JsonPropertyName("exe")]
    public required string Exe { get; init; }

    [JsonPropertyName("args")]
    public required string[] Args { get; init; }

    [JsonPropertyName("cwd")]
    public required string Cwd { get; init; }

    [JsonPropertyName("job")]
    public required bool Job { get; init; }

    [JsonPropertyName("mode")]
    public required string Mode { get; init; }
}

public sealed record ProcExitEvent : BaseEvent
{
    [JsonPropertyName("exitCode")]
    public required int ExitCode { get; init; }

    [JsonPropertyName("durationMs")]
    public required int DurationMs { get; init; }
}

public sealed record ProcSpawnEvent : BaseEvent
{
    [JsonPropertyName("childPid")]
    public required int ChildPid { get; init; }

    [JsonPropertyName("ppid")]
    public required int Ppid { get; init; }

    [JsonPropertyName("exe")]
    public string? Exe { get; init; }
}

#endregion

#region Drives.Inventory

public sealed record DrivesInventoryResponse
{
    [JsonPropertyName("drives")]
    public required DriveDto[] Drives { get; init; }
}

public sealed record DriveDto
{
    [JsonPropertyName("letter")]
    public string? Letter { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("pnpId")]
    public string? PnpId { get; init; }

    [JsonPropertyName("mediaLoaded")]
    public bool? MediaLoaded { get; init; }

    [JsonPropertyName("mediaPresent")]
    public bool MediaPresent { get; init; }

    [JsonPropertyName("volumeMounted")]
    public bool VolumeMounted { get; init; }

    [JsonPropertyName("trayOpen")]
    public bool TrayOpen { get; init; }

    [JsonPropertyName("devicePath")]
    public string? DevicePath { get; init; }

    [JsonPropertyName("fs")]
    public string? FileSystem { get; init; }

    [JsonPropertyName("label")]
    public string? Label { get; init; }

    [JsonPropertyName("sizeGB")]
    public double? SizeGB { get; init; }

    [JsonPropertyName("freeGB")]
    public double? FreeGB { get; init; }

    [JsonPropertyName("status")]
    public string Status { get; init; } = "idle";

    [JsonPropertyName("epoch")]
    public int Epoch { get; init; }

    // Diagnostic info
    [JsonPropertyName("isHealthy")]
    public bool? IsHealthy { get; init; }

    [JsonPropertyName("warningMessage")]
    public string? WarningMessage { get; init; }

    [JsonPropertyName("transferMode")]
    public string? TransferMode { get; init; }

    [JsonPropertyName("isPioMode")]
    public bool? IsPioMode { get; init; }

    [JsonPropertyName("estimatedSpeedMBps")]
    public double? EstimatedSpeedMBps { get; init; }
}

#endregion

#region Drives.Eject

public sealed record DrivesEjectRequest
{
    [JsonPropertyName("drive")]
    public required string Drive { get; init; }
}

public sealed record DrivesEjectResponse
{
    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }

    [JsonPropertyName("trayOpen")]
    public bool TrayOpen { get; init; }

    [JsonPropertyName("mediaPresent")]
    public bool MediaPresent { get; init; }

    [JsonPropertyName("volumeMounted")]
    public bool VolumeMounted { get; init; }
}

#endregion

#region MakeMkv.StartRip

public sealed record MakeMkvStartRipRequest
{
    [JsonPropertyName("runId")]
    public required string RunId { get; init; }

    [JsonPropertyName("drive")]
    public required string Drive { get; init; }

    [JsonPropertyName("destination")]
    public required string Destination { get; init; }

    [JsonPropertyName("minLengthSeconds")]
    public int MinLengthSeconds { get; init; } = 1200;

    [JsonPropertyName("mode")]
    public string? Mode { get; init; }

    [JsonPropertyName("makemkvPath")]
    public string MakemkvPath { get; init; } = @"C:\Program Files (x86)\MakeMKV\makemkvcon.exe";
}

public sealed record MakeMkvStartRipResponse
{
    [JsonPropertyName("ok")]
    public required bool Ok { get; init; }

    [JsonPropertyName("runId")]
    public string? RunId { get; init; }

    [JsonPropertyName("pid")]
    public int Pid { get; init; }

    [JsonPropertyName("mode")]
    public string? Mode { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }

    [JsonPropertyName("diagnosticWarning")]
    public string? DiagnosticWarning { get; init; }
}

#endregion

#region MakeMkv.CheckDuplicate

public sealed record MakeMkvCheckDuplicateRequest
{
    [JsonPropertyName("baseRipFolder")]
    public required string BaseRipFolder { get; init; }

    [JsonPropertyName("discLabel")]
    public required string DiscLabel { get; init; }
}

public sealed record MakeMkvCheckDuplicateResponse
{
    [JsonPropertyName("isDuplicate")]
    public required bool IsDuplicate { get; init; }

    [JsonPropertyName("destinationPath")]
    public required string DestinationPath { get; init; }

    [JsonPropertyName("nextIndex")]
    public required int NextIndex { get; init; }

    [JsonPropertyName("existingMkvCount")]
    public required int ExistingMkvCount { get; init; }

    [JsonPropertyName("existingPath")]
    public string? ExistingPath { get; init; }
}

#endregion

#region Drives.Diagnostics

public sealed record DrivesDiagnosticsRequest
{
    [JsonPropertyName("drive")]
    public required string Drive { get; init; }
}

public sealed record DrivesDiagnosticsResponse
{
    [JsonPropertyName("driveLetter")]
    public required string DriveLetter { get; init; }

    [JsonPropertyName("isHealthy")]
    public required bool IsHealthy { get; init; }

    [JsonPropertyName("warningMessage")]
    public string? WarningMessage { get; init; }

    [JsonPropertyName("transferMode")]
    public string? TransferMode { get; init; }

    [JsonPropertyName("transferModeCurrent")]
    public string? TransferModeCurrent { get; init; }

    [JsonPropertyName("isUsingPioMode")]
    public bool IsUsingPioMode { get; init; }

    [JsonPropertyName("ideChannelNumber")]
    public int? IdeChannelNumber { get; init; }

    [JsonPropertyName("controllerName")]
    public string? ControllerName { get; init; }

    [JsonPropertyName("maxReadSpeedKBps")]
    public ulong? MaxReadSpeedKBps { get; init; }

    [JsonPropertyName("maxWriteSpeedKBps")]
    public ulong? MaxWriteSpeedKBps { get; init; }

    [JsonPropertyName("errorRate")]
    public uint? ErrorRate { get; init; }

    [JsonPropertyName("estimatedRipSpeedMBps")]
    public double? EstimatedRipSpeedMBps { get; init; }

    [JsonPropertyName("estimatedFullDiscRipMinutes")]
    public double? EstimatedFullDiscRipMinutes { get; init; }
}

#endregion
