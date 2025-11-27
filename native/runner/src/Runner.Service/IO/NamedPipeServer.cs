using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Runner.Service.Config;
using Runner.Service.Rpc;

namespace Runner.Service.IO;

/// <summary>
/// Named pipe JSON-RPC server
/// </summary>
public sealed class NamedPipeServer
{
    private readonly ILogger<NamedPipeServer> _logger;
    private readonly AppConfig _config;
    private readonly RpcRouter _router;
    private CancellationTokenSource? _cts;
    private Task? _serverTask;

    public NamedPipeServer(
        ILogger<NamedPipeServer> logger,
        AppConfig config,
        RpcRouter router)
    {
        _logger = logger;
        _config = config;
        _router = router;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting Named Pipe server: {PipeName}", _config.ControlPipeName);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _serverTask = Task.Run(() => RunServerAsync(_cts.Token), ct);

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        _logger.LogInformation("Stopping Named Pipe server");

        _cts?.Cancel();

        if (_serverTask != null)
        {
            await _serverTask;
        }
    }

    private async Task RunServerAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    _config.ControlPipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                _logger.LogDebug("Waiting for client connection...");
                await pipe.WaitForConnectionAsync(ct);
                _logger.LogInformation("Client connected");

                await HandleClientAsync(pipe, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in pipe server");
                await Task.Delay(1000, ct);
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe, CancellationToken ct)
    {
        using var reader = new StreamReader(pipe, new UTF8Encoding(false), leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        var writerLock = new SemaphoreSlim(1, 1); // Ensure responses are written sequentially

        try
        {
            while (!ct.IsCancellationRequested && pipe.IsConnected)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line == null)
                    break;

                _logger.LogDebug("Received RPC request: {Request}", line);

                // Process each request concurrently (don't await here)
                var requestStartTime = DateTime.UtcNow;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var response = await ProcessRequestAsync(line, ct);
                        var processingTime = (DateTime.UtcNow - requestStartTime).TotalMilliseconds;

                        // Lock when writing response to ensure responses don't interleave
                        await writerLock.WaitAsync(ct);
                        try
                        {
                            _logger.LogDebug("Sending RPC response ({ProcessingTimeMs}ms): {Response}",
                                (int)processingTime, response);
                            await writer.WriteLineAsync(response);
                        }
                        finally
                        {
                            writerLock.Release();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error processing request");
                    }
                }, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling client");
        }
    }

    private async Task<string> ProcessRequestAsync(string requestJson, CancellationToken ct)
    {
        try
        {
            // Use case-insensitive deserialization and camelCase serialization
            var deserializeOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var serializeOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var request = JsonSerializer.Deserialize<JsonRpcRequest>(requestJson, deserializeOptions);
            if (request == null)
                return CreateErrorResponse(null, -32700, "Parse error");

            var result = await _router.RouteAsync(request.Method ?? string.Empty, request.Params, ct);

            // Serialize with camelCase naming
            return JsonSerializer.Serialize(new JsonRpcResponse
            {
                Id = request.Id,
                Result = result
            }, serializeOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing RPC request");
            return CreateErrorResponse(null, -32603, $"Internal error: {ex.Message}");
        }
    }

    private static string CreateErrorResponse(object? id, int code, string message)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        return JsonSerializer.Serialize(new JsonRpcResponse
        {
            Id = id,
            Error = new JsonRpcError
            {
                Code = code,
                Message = message
            }
        }, options);
    }

    private sealed class JsonRpcRequest
    {
        public string Jsonrpc { get; set; } = "2.0";
        public object? Id { get; set; }
        public string Method { get; set; } = string.Empty;
        public JsonElement Params { get; set; }
    }

    private sealed class JsonRpcResponse
    {
        public string Jsonrpc { get; set; } = "2.0";
        public object? Id { get; set; }
        public object? Result { get; set; }
        public JsonRpcError? Error { get; set; }
    }

    private sealed class JsonRpcError
    {
        public int Code { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
