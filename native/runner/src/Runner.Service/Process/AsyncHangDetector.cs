using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Runner.Service.Process;

/// <summary>
/// Async, cached hang detector that runs on background threads
/// Prevents blocking RPC calls by maintaining a cache of hang states
/// </summary>
public sealed class AsyncHangDetector : IDisposable
{
    private readonly ILogger<AsyncHangDetector> _logger;
    private readonly HangDetector _syncDetector;
    private readonly ConcurrentDictionary<int, HangState> _hangCache = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _updateSemaphore = new(1, 1);

    private const int CACHE_TTL_MS = 2000; // Cache results for 2 seconds
    private const int MAX_CONCURRENT_CHECKS = 3; // Limit parallel hang checks

    private class HangState
    {
        public bool IsHung { get; set; }
        public DateTime LastChecked { get; set; }
        public bool IsChecking { get; set; }
    }

    public AsyncHangDetector(ILogger<AsyncHangDetector> logger, HangDetector syncDetector)
    {
        _logger = logger;
        _syncDetector = syncDetector;
    }

    /// <summary>
    /// Get hang status for a process (returns cached value if available)
    /// This is non-blocking and returns immediately
    /// </summary>
    public bool IsProcessHung(int pid)
    {
        // Check cache first
        if (_hangCache.TryGetValue(pid, out var state))
        {
            var age = DateTime.UtcNow - state.LastChecked;
            if (age.TotalMilliseconds < CACHE_TTL_MS)
            {
                return state.IsHung;
            }
        }

        // Cache miss or stale - return false and trigger async update
        TriggerAsyncUpdate(pid);
        return false; // Default to not hung while checking
    }

    /// <summary>
    /// Update hang status for multiple PIDs asynchronously
    /// This runs in background and updates the cache
    /// </summary>
    public void UpdateHangStatusAsync(IEnumerable<int> pids)
    {
        // Fire and forget - don't wait for this to complete
        _ = Task.Run(async () =>
        {
            try
            {
                // Try to acquire semaphore with timeout - don't block if already updating
                if (!await _updateSemaphore.WaitAsync(0, _cts.Token))
                {
                    // Another update is in progress, skip this one
                    return;
                }

                try
                {
                    // Use Parallel.ForEach with controlled parallelism
                    var options = new ParallelOptions
                    {
                        MaxDegreeOfParallelism = MAX_CONCURRENT_CHECKS,
                        CancellationToken = _cts.Token
                    };

                    await Task.Run(() =>
                    {
                        Parallel.ForEach(pids, options, pid =>
                        {
                            if (_cts.Token.IsCancellationRequested)
                                return;

                            UpdateSingleProcess(pid);
                        });
                    }, _cts.Token);
                }
                finally
                {
                    _updateSemaphore.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Expected during shutdown
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating hang status");
            }
        }, _cts.Token);
    }

    /// <summary>
    /// Trigger async update for a single PID (non-blocking)
    /// </summary>
    private void TriggerAsyncUpdate(int pid)
    {
        var state = _hangCache.GetOrAdd(pid, _ => new HangState
        {
            IsHung = false,
            LastChecked = DateTime.MinValue,
            IsChecking = false
        });

        // Don't start a new check if already checking
        if (state.IsChecking)
            return;

        state.IsChecking = true;

        _ = Task.Run(() =>
        {
            try
            {
                UpdateSingleProcess(pid);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to update hang status for PID {Pid}", pid);
            }
            finally
            {
                state.IsChecking = false;
            }
        }, _cts.Token);
    }

    /// <summary>
    /// Update hang status for a single process (blocking, but runs on background thread)
    /// </summary>
    private void UpdateSingleProcess(int pid)
    {
        try
        {
            // Check if process exists first (fast check)
            if (!ProcessExists(pid))
            {
                _hangCache.TryRemove(pid, out _);
                return;
            }

            // Use timeout to prevent indefinite blocking
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var checkTask = Task.Run(() => _syncDetector.IsProcessHung(pid), cts.Token);

            if (checkTask.Wait(3000))
            {
                var isHung = checkTask.Result;

                _hangCache.AddOrUpdate(pid,
                    _ => new HangState { IsHung = isHung, LastChecked = DateTime.UtcNow, IsChecking = false },
                    (_, state) =>
                    {
                        state.IsHung = isHung;
                        state.LastChecked = DateTime.UtcNow;
                        state.IsChecking = false;
                        return state;
                    });
            }
            else
            {
                // Timeout - assume not hung
                _logger.LogWarning("Hang check timeout for PID {Pid}, assuming not hung", pid);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error checking hang status for PID {Pid}", pid);

            // On error, remove from cache (will retry on next request)
            _hangCache.TryRemove(pid, out _);
        }
    }

    /// <summary>
    /// Fast check if process exists without blocking
    /// </summary>
    private static bool ProcessExists(int pid)
    {
        try
        {
            // OpenProcess is fast and doesn't block
            var handle = OpenProcess(ProcessAccessFlags.QueryLimitedInformation, false, pid);
            if (handle == IntPtr.Zero)
                return false;

            CloseHandle(handle);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Clean up expired cache entries
    /// </summary>
    public void CleanupCache()
    {
        var now = DateTime.UtcNow;
        var expiredKeys = _hangCache
            .Where(kvp => (now - kvp.Value.LastChecked).TotalSeconds > 10)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            _hangCache.TryRemove(key, out _);
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        _updateSemaphore.Dispose();
    }

    // ===== P/Invoke for fast process existence check =====

    [Flags]
    private enum ProcessAccessFlags : uint
    {
        QueryLimitedInformation = 0x1000,
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(ProcessAccessFlags processAccess, bool bInheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
