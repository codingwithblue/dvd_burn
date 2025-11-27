using Microsoft.Extensions.Logging;

namespace Runner.Service.Config;

/// <summary>
/// Application configuration
/// </summary>
public sealed class AppConfig
{
    private readonly ILogger<AppConfig> _logger;

    public AppConfig(ILogger<AppConfig> logger)
    {
        _logger = logger;

        // Named pipe names
        ControlPipeName = Environment.GetEnvironmentVariable("RUNNER_PIPE_CTL") ?? "DvdrRunnerCtl";
        StreamPipeName = Environment.GetEnvironmentVariable("RUNNER_PIPE_STREAM") ?? "DvdrRunnerStream";

        // Retention
        MaxRuns = int.TryParse(Environment.GetEnvironmentVariable("RUNNER_LOG_RETENTION_RUNS"), out var maxRuns)
            ? maxRuns
            : 100;

        MaxLogSizeMB = int.TryParse(Environment.GetEnvironmentVariable("RUNNER_LOG_MAX_SIZE_MB"), out var maxSize)
            ? maxSize
            : 100;

        // Paths
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        LogsDirectory = Path.Combine(appData, "DvdRunner", "logs", "runs");
        DatabasePath = Path.Combine(appData, "DvdRunner", "data", "events.db");

        EnsureDirectories();
    }

    public string ControlPipeName { get; }
    public string StreamPipeName { get; }
    public int MaxRuns { get; }
    public int MaxLogSizeMB { get; }
    public string LogsDirectory { get; }
    public string DatabasePath { get; }

    private void EnsureDirectories()
    {
        try
        {
            Directory.CreateDirectory(LogsDirectory);
            var dbDir = Path.GetDirectoryName(DatabasePath);
            if (!string.IsNullOrEmpty(dbDir))
            {
                Directory.CreateDirectory(dbDir);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create directories");
        }
    }
}
