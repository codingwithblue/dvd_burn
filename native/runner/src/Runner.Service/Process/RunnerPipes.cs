using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Runner.Service.Config;

namespace Runner.Service.Process;

/// <summary>
/// Process runner using redirected stdout/stderr pipes
/// </summary>
public sealed class RunnerPipes : IProcessRunner
{
    private readonly ILogger<RunnerPipes> _logger;
    private readonly AppConfig _config;
    private readonly string _runId;
    private System.Diagnostics.Process? _process;
    private bool _disposed;

    public RunnerPipes(ILogger<RunnerPipes> logger, AppConfig config, string runId)
    {
        _logger = logger;
        _config = config;
        _runId = runId;
    }

    public string Mode => "pipes";

    public event EventHandler<OutputReceivedEventArgs>? OutputReceived;

    public Task<int> StartAsync(
        string exe,
        string[] args,
        string? cwd,
        Dictionary<string, string>? env,
        CancellationToken ct)
    {
        _logger.LogInformation("Starting process with pipes: {Exe}", exe);

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = cwd ?? Environment.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        if (env != null)
        {
            foreach (var (key, value) in env)
            {
                psi.Environment[key] = value;
            }
        }

        _process = new System.Diagnostics.Process
        {
            StartInfo = psi,
            EnableRaisingEvents = true
        };

        // Hook output events
        _process.OutputDataReceived += (s, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                OutputReceived?.Invoke(this, new OutputReceivedEventArgs
                {
                    Stream = "stdout",
                    Data = e.Data + Environment.NewLine,
                    Bytes = System.Text.Encoding.UTF8.GetByteCount(e.Data)
                });
            }
        };

        _process.ErrorDataReceived += (s, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                OutputReceived?.Invoke(this, new OutputReceivedEventArgs
                {
                    Stream = "stderr",
                    Data = e.Data + Environment.NewLine,
                    Bytes = System.Text.Encoding.UTF8.GetByteCount(e.Data)
                });
            }
        };

        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        _logger.LogInformation("Process started with PID {Pid}", _process.Id);

        return Task.FromResult(_process.Id);
    }

    public async Task<int> WaitForExitAsync(CancellationToken ct)
    {
        if (_process == null)
            return -1;

        await _process.WaitForExitAsync(ct);
        return _process.ExitCode;
    }

    public void Kill()
    {
        if (_process != null && !_process.HasExited)
        {
            _logger.LogInformation("Killing process {Pid}", _process.Id);
            _process.Kill(entireProcessTree: true);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _process?.Dispose();
        _disposed = true;
    }
}
