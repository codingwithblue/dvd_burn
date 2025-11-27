using Microsoft.Extensions.Logging;
using Runner.Service.Config;

namespace Runner.Service.Process;

/// <summary>
/// Factory for creating process runners
/// </summary>
public sealed class ProcessRunnerFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly AppConfig _config;

    public ProcessRunnerFactory(ILoggerFactory loggerFactory, AppConfig config)
    {
        _loggerFactory = loggerFactory;
        _config = config;
    }

    public IProcessRunner Create(string mode, string runId)
    {
        return mode.ToLowerInvariant() switch
        {
            "conpty" => new RunnerConPty(_loggerFactory.CreateLogger<RunnerConPty>(), _config, runId),
            "pipes" => new RunnerPipes(_loggerFactory.CreateLogger<RunnerPipes>(), _config, runId),
            _ => throw new ArgumentException($"Unknown mode: {mode}", nameof(mode))
        };
    }
}

/// <summary>
/// Common interface for process runners
/// </summary>
public interface IProcessRunner : IDisposable
{
    string Mode { get; }
    Task<int> StartAsync(
        string exe,
        string[] args,
        string? cwd,
        Dictionary<string, string>? env,
        CancellationToken ct);
    Task<int> WaitForExitAsync(CancellationToken ct);
    void Kill();
    event EventHandler<OutputReceivedEventArgs>? OutputReceived;
}

public sealed class OutputReceivedEventArgs : EventArgs
{
    public required string Stream { get; init; }
    public required string Data { get; init; }
    public required int Bytes { get; init; }
}
