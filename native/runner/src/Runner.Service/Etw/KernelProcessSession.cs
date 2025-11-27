using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Extensions.Logging;

namespace Runner.Service.Etw;

/// <summary>
/// ETW session for tracking process creation/termination events
/// Uses TraceEvent library to monitor Microsoft-Windows-Kernel-Process events
/// </summary>
public sealed class KernelProcessSession : IDisposable
{
    private readonly ILogger<KernelProcessSession> _logger;
    private TraceEventSession? _session;
    private Thread? _processingThread;
    private CancellationTokenSource? _cts;
    private bool _running;

    public KernelProcessSession(ILogger<KernelProcessSession> logger)
    {
        _logger = logger;
    }

    public event EventHandler<ProcessEventArgs>? ProcessStarted;
    public event EventHandler<ProcessEventArgs>? ProcessExited;

    public Task StartAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting ETW Kernel Process session");

        try
        {
            // Create a unique session name
            var sessionName = "DvdRunnerProcessSession_" + Guid.NewGuid().ToString("N").Substring(0, 8);

            // Create real-time ETW session
            _session = new TraceEventSession(sessionName, TraceEventSessionOptions.Create);

            // Enable kernel process events
            _session.EnableKernelProvider(
                KernelTraceEventParser.Keywords.Process | KernelTraceEventParser.Keywords.ImageLoad,
                KernelTraceEventParser.Keywords.Process);

            _logger.LogInformation("ETW session created: {SessionName}", sessionName);

            // Start processing in background thread
            _cts = new CancellationTokenSource();
            _processingThread = new Thread(() => ProcessEvents(_cts.Token))
            {
                IsBackground = true,
                Name = "ETW Process Events"
            };

            _running = true;
            _processingThread.Start();

            _logger.LogInformation("ETW session started successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start ETW session. Process tree tracking will not be available.");
            _logger.LogWarning("Note: ETW requires Administrator privileges");
        }

        return Task.CompletedTask;
    }

    private void ProcessEvents(CancellationToken ct)
    {
        if (_session == null) return;

        try
        {
            var source = _session.Source;

            // Subscribe to process start events
            source.Kernel.ProcessStart += data =>
            {
                try
                {
                    ProcessStarted?.Invoke(this, new ProcessEventArgs
                    {
                        Pid = data.ProcessID,
                        ParentPid = data.ParentID,
                        ImageFileName = data.ImageFileName,
                        Timestamp = data.TimeStamp
                    });

                    _logger.LogDebug("Process started: PID {Pid}, Parent {ParentPid}, Image {Image}",
                        data.ProcessID, data.ParentID, data.ImageFileName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error handling ProcessStart event");
                }
            };

            // Subscribe to process stop events
            source.Kernel.ProcessStop += data =>
            {
                try
                {
                    ProcessExited?.Invoke(this, new ProcessEventArgs
                    {
                        Pid = data.ProcessID,
                        ParentPid = data.ParentID,
                        ImageFileName = data.ImageFileName,
                        Timestamp = data.TimeStamp
                    });

                    _logger.LogDebug("Process exited: PID {Pid}, Image {Image}",
                        data.ProcessID, data.ImageFileName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error handling ProcessStop event");
                }
            };

            _logger.LogInformation("Starting ETW event processing loop");

            // Process events (blocking call)
            source.Process();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ETW event processing failed");
        }
    }

    public Task StopAsync(CancellationToken ct)
    {
        _logger.LogInformation("Stopping ETW session");

        _running = false;
        _cts?.Cancel();

        if (_session != null)
        {
            try
            {
                _session.Stop();
                _logger.LogInformation("ETW session stopped");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error stopping ETW session");
            }
        }

        // Wait for processing thread to finish
        if (_processingThread != null && _processingThread.IsAlive)
        {
            if (!_processingThread.Join(TimeSpan.FromSeconds(5)))
            {
                _logger.LogWarning("ETW processing thread did not stop gracefully");
            }
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _cts?.Dispose();
        _session?.Dispose();
    }
}

public sealed class ProcessEventArgs : EventArgs
{
    public required int Pid { get; init; }
    public required int ParentPid { get; init; }
    public string? ImageFileName { get; init; }
    public required DateTime Timestamp { get; init; }
}
