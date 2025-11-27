using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Runner.Service.Interop;

namespace Runner.Service.Process;

/// <summary>
/// Manages Windows Job Objects for process tree control
/// </summary>
public sealed class JobObjectManager : IDisposable
{
    private readonly ILogger<JobObjectManager> _logger;
    private nint _jobHandle;
    private bool _disposed;

    public JobObjectManager(ILogger<JobObjectManager> logger, string? jobName = null, TimeSpan? cpuTimeLimit = null)
    {
        _logger = logger;
        _jobHandle = NativeMethods.CreateJobObject(nint.Zero, jobName);

        if (_jobHandle == nint.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Failed to create job object. Error: {error}");
        }

        // Set KILL_ON_JOB_CLOSE and optionally CPU time limits
        SetLimits(cpuTimeLimit);
        _logger.LogInformation("Job object created: {JobName}", jobName ?? "(anonymous)");
    }

    public nint Handle => _jobHandle;

    private void SetLimits(TimeSpan? cpuTimeLimit)
    {
        var limitFlags = JOB_OBJECT_LIMIT.KILL_ON_JOB_CLOSE;

        // Convert TimeSpan to 100-nanosecond units for Windows
        long perProcessUserTimeLimit = 0;

        if (cpuTimeLimit.HasValue)
        {
            limitFlags |= JOB_OBJECT_LIMIT.PROCESS_TIME;
            // Windows expects time in 100-nanosecond intervals
            perProcessUserTimeLimit = cpuTimeLimit.Value.Ticks;
            _logger.LogInformation("Setting CPU time limit: {Limit}", cpuTimeLimit.Value);
        }

        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = (uint)limitFlags,
                PerProcessUserTimeLimit = perProcessUserTimeLimit
            }
        };

        var infoPtr = Marshal.AllocHGlobal(Marshal.SizeOf(info));
        try
        {
            Marshal.StructureToPtr(info, infoPtr, false);

            if (!NativeMethods.SetInformationJobObject(
                _jobHandle,
                JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation,
                infoPtr,
                (uint)Marshal.SizeOf(info)))
            {
                var error = Marshal.GetLastWin32Error();
                _logger.LogWarning("Failed to set job limits. Error: {Error}", error);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(infoPtr);
        }
    }

    public bool AssignProcess(nint processHandle, int pid)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(JobObjectManager));

        if (NativeMethods.AssignProcessToJobObject(_jobHandle, processHandle))
        {
            _logger.LogDebug("Assigned process {Pid} to job", pid);
            return true;
        }

        var error = Marshal.GetLastWin32Error();
        _logger.LogWarning("Failed to assign process {Pid} to job. Error: {Error}", pid, error);
        return false;
    }

    public bool TerminateAll(uint exitCode = 1)
    {
        if (_disposed)
            return false;

        _logger.LogInformation("Terminating all processes in job");

        if (NativeMethods.TerminateJobObject(_jobHandle, exitCode))
        {
            return true;
        }

        var error = Marshal.GetLastWin32Error();
        _logger.LogError("Failed to terminate job. Error: {Error}", error);
        return false;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        if (_jobHandle != nint.Zero)
        {
            NativeMethods.CloseHandle(_jobHandle);
            _jobHandle = nint.Zero;
        }

        _disposed = true;
    }
}
