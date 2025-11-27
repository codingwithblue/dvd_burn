using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Runner.Service.Rpc;
using Runner.Service.Etw;
using Runner.Service.IO;
using Microsoft.Extensions.Logging.Abstractions;

namespace Runner.Service.Process;

/// <summary>
/// Manages active process runs
/// </summary>
public sealed class RunnerManager
{
    private readonly ILogger<RunnerManager> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ProcessRunnerFactory _runnerFactory;
    private readonly EventBatcher _batcher;
    private readonly ConcurrentDictionary<string, RunContext> _runs = new();
    private readonly ConcurrentDictionary<string, List<LogLine>> _logs = new();
    private readonly ConcurrentDictionary<string, List<ProcessTreeNode>> _processTrees = new();
    private readonly ConcurrentDictionary<int, string> _pidToRunId = new(); // Maps PID to runId
    private KernelProcessSession? _etwSession;
    private readonly HangDetector _hangDetector;
    private readonly AsyncHangDetector _asyncHangDetector;
    private readonly Timer _cacheCleanupTimer;

    public RunnerManager(
        ILogger<RunnerManager> logger,
        ILoggerFactory loggerFactory,
        ProcessRunnerFactory runnerFactory,
        EventBatcher batcher)
    {
        _logger = logger;
        _loggerFactory = loggerFactory;
        _runnerFactory = runnerFactory;
        _batcher = batcher;
        _hangDetector = new HangDetector(loggerFactory.CreateLogger<HangDetector>());
        _asyncHangDetector = new AsyncHangDetector(
            loggerFactory.CreateLogger<AsyncHangDetector>(),
            _hangDetector);

        // Periodic cache cleanup every 30 seconds
        _cacheCleanupTimer = new Timer(_ =>
        {
            try
            {
                _asyncHangDetector.CleanupCache();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error during cache cleanup");
            }
        }, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    public void SetEtwSession(KernelProcessSession etwSession)
    {
        _etwSession = etwSession;

        // Subscribe to ETW process events
        _etwSession.ProcessStarted += OnProcessStarted;
        _etwSession.ProcessExited += OnProcessExited;
    }

    private void OnProcessStarted(object? sender, ProcessEventArgs e)
    {
        // Check if this process is part of any tracked process tree
        // This includes direct children AND all descendants (grandchildren, etc.)
        if (_pidToRunId.TryGetValue(e.ParentPid, out var runId))
        {
            // Parent is already tracked, so track this child too
            var node = new ProcessTreeNode
            {
                Pid = e.Pid,
                ParentPid = e.ParentPid,
                ImageFileName = e.ImageFileName ?? "unknown",
                StartTime = e.Timestamp
            };

            if (_processTrees.TryGetValue(runId, out var tree))
            {
                lock (tree)
                {
                    tree.Add(node);
                }
                _logger.LogDebug("[{RunId}] Process spawned: PID {Pid}, Parent {ParentPid}, Image {Image}",
                    runId, e.Pid, e.ParentPid, e.ImageFileName);
            }

            // Track this process so its children will also be tracked
            _pidToRunId[e.Pid] = runId;

            // Emit proc.spawn event
            var spawnEvent = new
            {
                type = "proc.spawn",
                ts = e.Timestamp.ToString("O"),
                runId = runId,
                pid = e.ParentPid,
                level = "info",
                msg = $"Process spawned: {e.ImageFileName ?? "unknown"} (PID {e.Pid})",
                childPid = e.Pid,
                ppid = e.ParentPid,
                exe = e.ImageFileName
            };
            _batcher.Enqueue(spawnEvent);
        }
    }

    private void OnProcessExited(object? sender, ProcessEventArgs e)
    {
        if (_pidToRunId.TryGetValue(e.Pid, out var runId))
        {
            if (_processTrees.TryGetValue(runId, out var tree))
            {
                lock (tree)
                {
                    var node = tree.FirstOrDefault(n => n.Pid == e.Pid);
                    if (node != null)
                    {
                        node.EndTime = e.Timestamp;
                    }
                }
            }
        }
    }

    public async Task<StartResponse> StartProcessAsync(StartRequest request, CancellationToken ct)
    {
        var runId = Guid.NewGuid().ToString();
        var mode = DetermineMode(request.Mode);

        _logger.LogInformation("Starting process: {Exe} (mode: {Mode}, runId: {RunId})",
            request.Exe, mode, runId);

        var runner = _runnerFactory.Create(mode, runId);
        var jobManager = new JobObjectManager(_loggerFactory.CreateLogger<JobObjectManager>());

        var context = new RunContext
        {
            RunId = runId,
            Runner = runner,
            JobManager = jobManager,
            Request = request
        };

        _runs[runId] = context;

        try
        {
            // Initialize log storage for this run
            var logList = new List<LogLine>();
            _logs[runId] = logList;

            // Subscribe to output events
            runner.OutputReceived += (sender, e) =>
            {
                _logger.LogDebug("[{RunId}] {Stream}: {Data}", runId, e.Stream, e.Data.TrimEnd());

                int seq;
                lock (logList)
                {
                    seq = logList.Count;
                }

                // Store the log line
                var logLine = new LogLine
                {
                    Seq = seq,
                    Ts = DateTime.UtcNow.ToString("O"),
                    RunId = runId,
                    Pid = context.RootPid,
                    Stream = e.Stream,
                    Data = e.Data,
                    Bytes = e.Bytes
                };

                lock (logList)
                {
                    logList.Add(logLine);
                }

                // Emit log.line event to stream
                var logEvent = new
                {
                    type = "log.line",
                    ts = logLine.Ts,
                    runId = logLine.RunId,
                    pid = logLine.Pid,
                    level = "info",
                    msg = logLine.Data.TrimEnd(),
                    stream = logLine.Stream,
                    bytes = logLine.Bytes,
                    seq = logLine.Seq
                };

                _batcher.Enqueue(logEvent);
            };

            var pid = await runner.StartAsync(
                request.Exe,
                request.Args,
                request.Cwd,
                request.Env,
                ct);

            context.RootPid = pid;

            // Track this PID for ETW correlation
            _pidToRunId[pid] = runId;

            // Initialize process tree with root node
            var rootNode = new ProcessTreeNode
            {
                Pid = pid,
                ParentPid = 0, // Root has no parent
                ImageFileName = request.Exe,
                StartTime = DateTime.UtcNow
            };
            _processTrees[runId] = new List<ProcessTreeNode> { rootNode };

            // Snapshot any child processes that may have already spawned
            // This catches children that start before ETW events are processed
            _ = Task.Run(async () =>
            {
                await Task.Delay(500); // Give process time to spawn children
                SnapshotChildProcesses(runId, pid);
            });

            // Emit proc.start event
            var startEvent = new
            {
                type = "proc.start",
                ts = DateTime.UtcNow.ToString("O"),
                runId = runId,
                pid = pid,
                level = "info",
                msg = $"Process started: {request.Exe}",
                exe = request.Exe,
                args = request.Args,
                cwd = request.Cwd ?? Environment.CurrentDirectory,
                job = true,
                mode = mode
            };
            _batcher.Enqueue(startEvent);

            // Monitor for exit
            var startTime = DateTime.UtcNow;
            _ = Task.Run(async () =>
            {
                try
                {
                    var exitCode = await runner.WaitForExitAsync(CancellationToken.None);
                    var duration = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;
                    _logger.LogInformation("Process {Pid} exited with code {ExitCode}", pid, exitCode);
                    context.ExitCode = exitCode;

                    // Emit proc.exit event
                    var exitEvent = new
                    {
                        type = "proc.exit",
                        ts = DateTime.UtcNow.ToString("O"),
                        runId = runId,
                        pid = pid,
                        level = "info",
                        msg = $"Process exited with code {exitCode}",
                        exitCode = exitCode,
                        durationMs = duration
                    };
                    _batcher.Enqueue(exitEvent);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error waiting for process {Pid}", pid);
                }
            });

            return new StartResponse
            {
                RunId = runId,
                Pid = pid,
                Mode = mode
            };
        }
        catch
        {
            _runs.TryRemove(runId, out _);
            runner.Dispose();
            jobManager.Dispose();
            throw;
        }
    }

    public Task<KillTreeResponse> KillTreeAsync(KillTreeRequest request, CancellationToken ct)
    {
        RunContext? context = null;

        if (request.RunId != null)
        {
            _runs.TryGetValue(request.RunId, out context);
        }
        else if (request.Pid.HasValue)
        {
            context = _runs.Values.FirstOrDefault(c => c.RootPid == request.Pid.Value);
        }

        if (context == null)
        {
            return Task.FromResult(new KillTreeResponse
            {
                Ok = false,
                Error = "Run not found"
            });
        }

        _logger.LogInformation("Killing process tree for run {RunId}", context.RunId);

        try
        {
            // First try graceful kill
            context.Runner.Kill();

            // Wait a bit
            Task.Delay(1000, ct).Wait(ct);

            // Then force kill via job object
            context.JobManager.TerminateAll();

            return Task.FromResult(new KillTreeResponse
            {
                Ok = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error killing process tree");
            return Task.FromResult(new KillTreeResponse
            {
                Ok = false,
                Error = ex.Message
            });
        }
    }

    public RunInfo[] ListRuns()
    {
        return _runs.Values.Select(c => new RunInfo
        {
            RunId = c.RunId,
            RootPid = c.RootPid,
            Exe = c.Request.Exe,
            StartTs = DateTime.UtcNow.ToString("O"), // TODO: track actual start time
            Mode = c.Runner.Mode
        }).ToArray();
    }

    private static string DetermineMode(string requested)
    {
        return requested.ToLowerInvariant() switch
        {
            "auto" => "pipes", // Use pipes until ConPTY issue resolved
            "conpty" => "conpty",
            "pipes" => "pipes",
            _ => "pipes"
        };
    }

    public LogLine[] GetLogs(string runId, int fromSeq, int toSeq)
    {
        if (!_logs.TryGetValue(runId, out var logList))
        {
            return Array.Empty<LogLine>();
        }

        lock (logList)
        {
            // Convert to inclusive range and clamp to valid indices
            var start = Math.Max(0, fromSeq);
            var end = Math.Min(logList.Count - 1, toSeq);

            if (start > end || start >= logList.Count)
            {
                return Array.Empty<LogLine>();
            }

            var count = end - start + 1;
            return logList.Skip(start).Take(count).ToArray();
        }
    }

    private sealed class RunContext
    {
        public required string RunId { get; init; }
        public required IProcessRunner Runner { get; init; }
        public required JobObjectManager JobManager { get; init; }
        public required StartRequest Request { get; init; }
        public int RootPid { get; set; }
        public int? ExitCode { get; set; }
        public DateTime StartTime { get; init; } = DateTime.UtcNow;
    }

    public ProcessTreeNode[] GetProcessTree(string runId)
    {
        if (!_processTrees.TryGetValue(runId, out var tree))
        {
            return Array.Empty<ProcessTreeNode>();
        }

        lock (tree)
        {
            // Get running PIDs
            var runningPids = tree
                .Where(node => node.EndTime == null)
                .Select(node => node.Pid)
                .ToList();

            // Trigger async hang detection update in background (non-blocking)
            if (runningPids.Count > 0)
            {
                _asyncHangDetector.UpdateHangStatusAsync(runningPids);
            }

            // Update hung status from cache (instant, non-blocking)
            foreach (var node in tree)
            {
                // Only check hang status for running processes
                if (node.EndTime == null)
                {
                    node.IsHung = _asyncHangDetector.IsProcessHung(node.Pid);
                }
            }

            return tree.ToArray();
        }
    }

    public sealed class LogLine
    {
        public required int Seq { get; init; }
        public required string Ts { get; init; }
        public required string RunId { get; init; }
        public required int Pid { get; init; }
        public required string Stream { get; init; }
        public required string Data { get; init; }
        public required int Bytes { get; init; }
    }

    public sealed class ProcessTreeNode
    {
        public required int Pid { get; init; }
        public required int ParentPid { get; init; }
        public required string ImageFileName { get; init; }
        public required DateTime StartTime { get; init; }
        public DateTime? EndTime { get; set; }
        public bool IsHung { get; set; } = false;
    }

    /// <summary>
    /// Snapshot existing child processes that may have spawned before ETW caught them
    /// Uses WMI to query parent-child relationships
    /// </summary>
    private void SnapshotChildProcesses(string runId, int rootPid)
    {
        try
        {
            var toProcess = new Queue<int>();
            toProcess.Enqueue(rootPid);
            var seen = new HashSet<int> { rootPid };

            // Build parent->children map using CIM (faster than WMI)
            var parentToChildren = new Dictionary<int, List<int>>();

            try
            {
                // Use CIM instead of WMI for better performance
                using var session = Microsoft.Management.Infrastructure.CimSession.Create(null);
                var instances = session.QueryInstances("root/cimv2", "WQL",
                    "SELECT ProcessId, ParentProcessId FROM Win32_Process");

                foreach (var instance in instances)
                {
                    try
                    {
                        var pid = Convert.ToInt32(instance.CimInstanceProperties["ProcessId"].Value);
                        var ppid = Convert.ToInt32(instance.CimInstanceProperties["ParentProcessId"].Value);

                        if (!parentToChildren.ContainsKey(ppid))
                        {
                            parentToChildren[ppid] = new List<int>();
                        }
                        parentToChildren[ppid].Add(pid);
                    }
                    catch
                    {
                        // Skip invalid entries
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "CIM query failed, falling back to WMI");

                // Fallback to WMI if CIM fails
                using var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT ProcessId, ParentProcessId FROM Win32_Process");
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    try
                    {
                        var pid = Convert.ToInt32(obj["ProcessId"]);
                        var ppid = Convert.ToInt32(obj["ParentProcessId"]);

                        if (!parentToChildren.ContainsKey(ppid))
                        {
                            parentToChildren[ppid] = new List<int>();
                        }
                        parentToChildren[ppid].Add(pid);
                    }
                    catch
                    {
                        // Skip invalid entries
                    }
                }
            }

            // BFS through process tree
            while (toProcess.Count > 0)
            {
                var parentPid = toProcess.Dequeue();

                if (parentToChildren.TryGetValue(parentPid, out var children))
                {
                    foreach (var childPid in children)
                    {
                        if (seen.Contains(childPid)) continue;
                        seen.Add(childPid);

                        // Check if we already tracked this via ETW
                        if (_pidToRunId.ContainsKey(childPid)) continue;

                        try
                        {
                            var proc = System.Diagnostics.Process.GetProcessById(childPid);

                            // Add to tracking
                            _pidToRunId[childPid] = runId;

                            var node = new ProcessTreeNode
                            {
                                Pid = childPid,
                                ParentPid = parentPid,
                                ImageFileName = proc.ProcessName + ".exe",
                                StartTime = proc.StartTime
                            };

                            if (_processTrees.TryGetValue(runId, out var tree))
                            {
                                lock (tree)
                                {
                                    tree.Add(node);
                                }
                                _logger.LogInformation("[{RunId}] Snapshot found child: PID {Pid}, Parent {ParentPid}, Image {Image}",
                                    runId, childPid, parentPid, node.ImageFileName);
                            }

                            // Emit proc.spawn event
                            var spawnEvent = new
                            {
                                type = "proc.spawn",
                                ts = proc.StartTime.ToString("O"),
                                runId = runId,
                                pid = parentPid,
                                level = "info",
                                msg = $"Process spawned (snapshot): {node.ImageFileName} (PID {childPid})",
                                childPid = childPid,
                                ppid = parentPid,
                                exe = node.ImageFileName
                            };
                            _batcher.Enqueue(spawnEvent);

                            proc.Dispose();

                            // Queue this child to check for its children
                            toProcess.Enqueue(childPid);
                        }
                        catch
                        {
                            // Process may have exited, skip
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{RunId}] Error snapshotting child processes", runId);
        }
    }
}
