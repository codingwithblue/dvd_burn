using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Runner.Service.IO;

/// <summary>
/// Writes NDJSON (newline-delimited JSON) events to a file
/// </summary>
public sealed class NdjsonWriter : IDisposable
{
    private readonly ILogger<NdjsonWriter> _logger;
    private readonly FileStream _fileStream;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private bool _disposed;

    public NdjsonWriter(ILogger<NdjsonWriter> logger, string filePath)
    {
        _logger = logger;

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _fileStream = new FileStream(
            filePath,
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous);

        _writer = new StreamWriter(_fileStream, System.Text.Encoding.UTF8) { AutoFlush = false };

        _logger.LogDebug("NDJSON writer opened: {FilePath}", filePath);
    }

    public async Task WriteEventAsync(object eventData, CancellationToken ct = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NdjsonWriter));

        await _lock.WaitAsync(ct);
        try
        {
            var json = JsonSerializer.Serialize(eventData);
            await _writer.WriteLineAsync(json);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task WriteEventsAsync(IEnumerable<object> events, CancellationToken ct = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NdjsonWriter));

        await _lock.WaitAsync(ct);
        try
        {
            foreach (var eventData in events)
            {
                var json = JsonSerializer.Serialize(eventData);
                await _writer.WriteLineAsync(json);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task FlushAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await _writer.FlushAsync(ct);
            await _fileStream.FlushAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _lock.Wait();
        try
        {
            _writer.Dispose();
            _fileStream.Dispose();
        }
        finally
        {
            _lock.Release();
            _lock.Dispose();
        }

        _disposed = true;
    }
}

/// <summary>
/// Factory for creating NDJSON writers
/// </summary>
public sealed class NdjsonWriterFactory
{
    private readonly ILoggerFactory _loggerFactory;

    public NdjsonWriterFactory(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    public NdjsonWriter Create(string filePath)
    {
        return new NdjsonWriter(_loggerFactory.CreateLogger<NdjsonWriter>(), filePath);
    }
}
