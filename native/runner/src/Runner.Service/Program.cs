using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Runner.Service.Config;
using Runner.Service.Diagnostics;
using Runner.Service.Drives;
using Runner.Service.Etw;
using Runner.Service.IO;
using Runner.Service.Logging;
using Runner.Service.MakeMkv;
using Runner.Service.Process;
using Runner.Service.Rpc;
using Serilog;

namespace Runner.Service;

internal class Program
{
    private static async Task<int> Main(string[] args)
    {
        // Set up Serilog early
        SerilogConfig.Configure();

        try
        {
            Log.Information("DVD Runner Service starting...");

            var host = Host.CreateDefaultBuilder(args)
                .UseSerilog()
                .ConfigureServices((context, services) =>
                {
                    // Configuration
                    services.AddSingleton<AppConfig>();

                    // IO layer
                    services.AddSingleton<NamedPipeServer>();
                    services.AddSingleton<StreamServer>();
                    services.AddSingleton<NdjsonWriterFactory>();
                    services.AddSingleton<EventBatcher>();

                    // Process management
                    services.AddSingleton<ProcessRunnerFactory>();
                    services.AddSingleton<RunnerManager>();

                    // ETW session
                    services.AddSingleton<KernelProcessSession>();

                    // Diagnostics
                    services.AddSingleton<DiagnosticsService>();

                    // DVD/Optical drives
                    services.AddSingleton<DriveInventory>();
                    services.AddSingleton<DriveEject>();
                    services.AddSingleton<DriveDiagnostics>();
                    services.AddSingleton<DriveNotifications>();

                    // MakeMKV
                    services.AddSingleton<MakeMkvOrchestrator>();
                    services.AddSingleton<DuplicateDetector>();

                    // RPC handlers
                    services.AddSingleton<RpcRouter>();

                    // Hosted service
                    services.AddHostedService<RunnerHostedService>();
                })
                .Build();

            await host.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
