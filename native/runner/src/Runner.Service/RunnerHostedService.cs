using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Runner.Service.Drives;
using Runner.Service.Etw;
using Runner.Service.IO;
using Runner.Service.Process;
using Runner.Service.Rpc;

namespace Runner.Service;

/// <summary>
/// Main hosted service that coordinates the runner components
/// </summary>
internal sealed class RunnerHostedService : IHostedService
{
    private readonly ILogger<RunnerHostedService> _logger;
    private readonly NamedPipeServer _pipeServer;
    private readonly StreamServer _streamServer;
    private readonly KernelProcessSession _etwSession;
    private readonly RunnerManager _runnerManager;
    private readonly DriveNotifications _driveNotifications;

    public RunnerHostedService(
        ILogger<RunnerHostedService> logger,
        NamedPipeServer pipeServer,
        StreamServer streamServer,
        KernelProcessSession etwSession,
        RunnerManager runnerManager,
        DriveNotifications driveNotifications)
    {
        _logger = logger;
        _pipeServer = pipeServer;
        _streamServer = streamServer;
        _etwSession = etwSession;
        _runnerManager = runnerManager;
        _driveNotifications = driveNotifications;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Runner Service...");

        // Start ETW session for process tracking
        await _etwSession.StartAsync(cancellationToken);

        // Wire ETW session to RunnerManager for process tree tracking
        _runnerManager.SetEtwSession(_etwSession);

        // Start drive change notifications
        _driveNotifications.Start();

        // Start named pipe server for RPC
        await _pipeServer.StartAsync(cancellationToken);

        _logger.LogInformation("Runner Service started successfully");
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping Runner Service...");

        await _pipeServer.StopAsync(cancellationToken);
        _driveNotifications.Stop();
        await _etwSession.StopAsync(cancellationToken);

        _logger.LogInformation("Runner Service stopped");
    }
}
