using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Runner.Service.IO;

/// <summary>
/// Batches events for efficient streaming to clients
/// Max 250 lines or 200ms, whichever comes first
/// </summary>
public sealed class EventBatcher
{
    private const int MaxBatchSize = 250;
    private const int MaxBatchMs = 200;

    private readonly ILogger<EventBatcher> _logger;
    private readonly ConcurrentQueue<object> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();

    public EventBatcher(ILogger<EventBatcher> logger)
    {
        _logger = logger;

        // Start background batcher
        _ = Task.Run(() => BatcherLoopAsync(_cts.Token));
    }

    public event EventHandler<BatchReadyEventArgs>? BatchReady;

    public void Enqueue(object eventData)
    {
        _queue.Enqueue(eventData);
        _signal.Release();
    }

    private async Task BatcherLoopAsync(CancellationToken ct)
    {
        var batch = new List<object>(MaxBatchSize);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                // Wait for first event or timeout
                await _signal.WaitAsync(TimeSpan.FromMilliseconds(MaxBatchMs), ct);

                // Collect events
                var startTime = DateTime.UtcNow;

                while (_queue.TryDequeue(out var evt))
                {
                    batch.Add(evt);

                    // Check batch limits
                    if (batch.Count >= MaxBatchSize)
                        break;

                    var elapsed = (DateTime.UtcNow - startTime).TotalMilliseconds;
                    if (elapsed >= MaxBatchMs)
                        break;
                }

                // Emit batch if we have events
                if (batch.Count > 0)
                {
                    BatchReady?.Invoke(this, new BatchReadyEventArgs
                    {
                        Events = batch.ToArray()
                    });

                    batch.Clear();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in batcher loop");
            }
        }
    }

    public void Stop()
    {
        _cts.Cancel();
    }
}

public sealed class BatchReadyEventArgs : EventArgs
{
    public required object[] Events { get; init; }
}
