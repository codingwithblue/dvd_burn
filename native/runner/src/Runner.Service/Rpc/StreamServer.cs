using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Runner.Service.IO;

namespace Runner.Service.Rpc;

/// <summary>
/// Named pipe server that streams events to clients as NDJSON
/// Listens on DvdrRunnerStream and pushes batches of events
/// </summary>
public sealed class StreamServer : IDisposable
{
    private readonly ILogger<StreamServer> _logger;
    private readonly EventBatcher _batcher;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _clientsLock = new();

    public StreamServer(ILogger<StreamServer> logger, EventBatcher batcher)
    {
        _logger = logger;
        _batcher = batcher;

        // Subscribe to batch events
        _batcher.BatchReady += OnBatchReady;

        // Start accepting clients
        _ = Task.Run(() => AcceptClientsAsync(_cts.Token));
    }

    private void OnBatchReady(object? sender, BatchReadyEventArgs e)
    {
        // Serialize batch as NDJSON
        var batch = new
        {
            type = "batch",
            lines = e.Events
        };

        var json = JsonSerializer.Serialize(batch);
        var line = json + "\n";

        // Broadcast to all connected clients
        lock (_clientsLock)
        {
            foreach (var client in _clients.ToArray())
            {
                try
                {
                    client.Write(line);
                    client.Flush();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to write to stream client, removing");
                    _clients.Remove(client);
                    try { client.Dispose(); } catch { }
                }
            }
        }
    }

    private async Task AcceptClientsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var pipe = new NamedPipeServerStream(
                    "DvdrRunnerStream",
                    PipeDirection.Out,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                _logger.LogDebug("Waiting for stream client connection...");
                await pipe.WaitForConnectionAsync(ct);
                _logger.LogInformation("Stream client connected");

                // Use UTF-8 without BOM to avoid JSON parsing issues
                var utf8NoBom = new UTF8Encoding(false);
                var writer = new StreamWriter(pipe, utf8NoBom)
                {
                    AutoFlush = true
                };

                lock (_clientsLock)
                {
                    _clients.Add(writer);
                }

                // Continue accepting more clients (multiple tabs, etc.)
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error accepting stream client");
                await Task.Delay(1000, ct);
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _batcher.BatchReady -= OnBatchReady;

        lock (_clientsLock)
        {
            foreach (var client in _clients)
            {
                try { client.Dispose(); } catch { }
            }
            _clients.Clear();
        }
    }
}
