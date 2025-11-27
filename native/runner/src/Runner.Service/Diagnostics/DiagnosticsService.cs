using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Runner.Service.Interop;
using Runner.Service.Rpc;

namespace Runner.Service.Diagnostics;

/// <summary>
/// Service for executing diagnostic actions on processes
/// </summary>
public sealed class DiagnosticsService
{
    private readonly ILogger<DiagnosticsService> _logger;

    public DiagnosticsService(ILogger<DiagnosticsService> logger)
    {
        _logger = logger;
    }

    public async Task<DiagnosticInvokeResponse> InvokeAsync(DiagnosticInvokeRequest request, CancellationToken ct)
    {
        _logger.LogInformation("Invoking diagnostic: {Action} on PID {Pid}", request.Action, request.Pid);

        try
        {
            var result = request.Action switch
            {
                "proc.inspect" => await ProcInspectAsync(request.Pid, ct),
                "proc.children" => await ProcChildrenAsync(request.Pid, ct),
                "proc.dump" => await ProcDumpAsync(request.Pid, request.Params, ct),
                "hang.check" => await HangCheckAsync(request.Pid, ct),
                "perf.sample" => await PerfSampleAsync(request.Pid, ct),
                "sys.listProcesses" => await SysListProcessesAsync(ct),
                _ => throw new NotImplementedException($"Action not implemented: {request.Action}")
            };

            return new DiagnosticInvokeResponse
            {
                Status = "ok",
                Data = result
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error invoking diagnostic {Action}", request.Action);
            return new DiagnosticInvokeResponse
            {
                Status = "error",
                Error = ex.Message
            };
        }
    }

    private async Task<object> ProcInspectAsync(int pid, CancellationToken ct)
    {
        await Task.CompletedTask; // Suppress async warning

        var handle = NativeMethods.OpenProcess(
            ProcessAccessRights.PROCESS_QUERY_INFORMATION,
            false,
            pid);

        if (handle == nint.Zero)
            throw new InvalidOperationException($"Failed to open process {pid}");

        try
        {
            NativeMethods.GetProcessTimes(
                handle,
                out var creation,
                out var exit,
                out var kernel,
                out var user);

            NativeMethods.GetProcessMemoryInfo(
                handle,
                out var memCounters,
                (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS>());

            return new
            {
                pid,
                creationTime = creation.ToDateTime().ToString("O"),
                kernelTimeMs = kernel.ToLong() / 10000,
                userTimeMs = user.ToLong() / 10000,
                workingSetMB = memCounters.WorkingSetSize / 1024 / 1024,
                peakWorkingSetMB = memCounters.PeakWorkingSetSize / 1024 / 1024
            };
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private async Task<object> ProcChildrenAsync(int pid, CancellationToken ct)
    {
        await Task.CompletedTask;

        var children = new List<object>();
        var snapshot = NativeMethods.CreateToolhelp32Snapshot(
            SnapshotFlags.TH32CS_SNAPPROCESS,
            0);

        if (snapshot == NativeMethods.INVALID_HANDLE_VALUE)
            throw new InvalidOperationException("Failed to create process snapshot");

        try
        {
            var entry = new PROCESSENTRY32 { dwSize = Marshal.SizeOf<PROCESSENTRY32>() };

            if (NativeMethods.Process32First(snapshot, ref entry))
            {
                do
                {
                    if (entry.th32ParentProcessID == pid)
                    {
                        children.Add(new
                        {
                            pid = entry.th32ProcessID,
                            ppid = entry.th32ParentProcessID,
                            name = entry.szExeFile
                        });
                    }
                } while (NativeMethods.Process32Next(snapshot, ref entry));
            }

            return new { children };
        }
        finally
        {
            NativeMethods.CloseHandle(snapshot);
        }
    }

    private async Task<object> ProcDumpAsync(int pid, Dictionary<string, object>? parameters, CancellationToken ct)
    {
        await Task.CompletedTask;

        var handle = NativeMethods.OpenProcess(
            ProcessAccessRights.PROCESS_QUERY_INFORMATION | ProcessAccessRights.PROCESS_VM_READ,
            false,
            pid);

        if (handle == nint.Zero)
            throw new InvalidOperationException($"Failed to open process {pid}");

        try
        {
            var dumpPath = Path.Combine(Path.GetTempPath(), $"process_{pid}_{DateTime.UtcNow:yyyyMMddHHmmss}.dmp");
            using var fileStream = File.Create(dumpPath);

            var success = NativeMethods.MiniDumpWriteDump(
                handle,
                (uint)pid,
                fileStream.SafeFileHandle.DangerousGetHandle(),
                MINIDUMP_TYPE.MiniDumpNormal,
                nint.Zero,
                nint.Zero,
                nint.Zero);

            if (!success)
            {
                var error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"MiniDumpWriteDump failed. Error: {error}");
            }

            return new
            {
                path = dumpPath,
                size = new FileInfo(dumpPath).Length,
                dumpType = "MiniDumpNormal"
            };
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private async Task<object> HangCheckAsync(int pid, CancellationToken ct)
    {
        await Task.CompletedTask;

        // TODO: Implement hang detection with IsHungAppWindow/SendMessageTimeout
        return new
        {
            isHung = false,
            timeout = 5000
        };
    }

    private async Task<object> PerfSampleAsync(int pid, CancellationToken ct)
    {
        await Task.CompletedTask;

        var handle = NativeMethods.OpenProcess(
            ProcessAccessRights.PROCESS_QUERY_INFORMATION,
            false,
            pid);

        if (handle == nint.Zero)
            throw new InvalidOperationException($"Failed to open process {pid}");

        try
        {
            NativeMethods.GetProcessMemoryInfo(
                handle,
                out var memCounters,
                (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS>());

            return new
            {
                pid,
                memoryMB = memCounters.WorkingSetSize / 1024 / 1024,
                pagefileUsageMB = memCounters.PagefileUsage / 1024 / 1024
            };
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private async Task<object> SysListProcessesAsync(CancellationToken ct)
    {
        await Task.CompletedTask;

        var processes = new List<object>();
        var snapshot = NativeMethods.CreateToolhelp32Snapshot(
            SnapshotFlags.TH32CS_SNAPPROCESS,
            0);

        if (snapshot == NativeMethods.INVALID_HANDLE_VALUE)
            throw new InvalidOperationException("Failed to create process snapshot");

        try
        {
            var entry = new PROCESSENTRY32 { dwSize = Marshal.SizeOf<PROCESSENTRY32>() };

            if (NativeMethods.Process32First(snapshot, ref entry))
            {
                do
                {
                    // Try to get full executable path
                    string exePath = "";
                    var handle = NativeMethods.OpenProcess(
                        ProcessAccessRights.PROCESS_QUERY_LIMITED_INFORMATION,
                        false,
                        (int)entry.th32ProcessID);

                    if (handle != nint.Zero)
                    {
                        try
                        {
                            var buffer = new char[1024];
                            int size = buffer.Length;
                            if (NativeMethods.QueryFullProcessImageName(handle, 0, buffer, ref size))
                            {
                                exePath = new string(buffer, 0, size);
                            }
                        }
                        finally
                        {
                            NativeMethods.CloseHandle(handle);
                        }
                    }

                    // Fall back to exe name if we couldn't get full path
                    if (string.IsNullOrEmpty(exePath))
                    {
                        exePath = entry.szExeFile;
                    }

                    processes.Add(new
                    {
                        pid = (int)entry.th32ProcessID,
                        name = entry.szExeFile,
                        exe = exePath
                    });
                } while (NativeMethods.Process32Next(snapshot, ref entry));
            }

            return new { processes };
        }
        finally
        {
            NativeMethods.CloseHandle(snapshot);
        }
    }
}
