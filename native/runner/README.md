# DVD Runner Service (.NET 8)

C# service that provides ConPTY-based process management with Job Objects and ETW tracking.

## Features

- **ConPTY Support**: Interactive console with color/VT sequences
- **Pipe Fallback**: Standard stdout/stderr redirection
- **Job Objects**: Reliable process tree termination
- **ETW Integration**: Real-time process spawn/exit tracking (stub)
- **Diagnostics**: P/Invoke toolkit for process inspection, dumps, hang detection
- **Named Pipe RPC**: JSON-RPC server for Electron integration

## Build

```powershell
# Debug build
dotnet build

# Release build (single-file exe)
dotnet publish -c Release -r win-x64 /p:PublishSingleFile=true

# Output: bin\Release\net8.0-windows\win-x64\publish\Runner.Service.exe
```

## Test

```powershell
dotnet test
```

## Architecture

```
Runner.Service/
├─ Program.cs              # Entry point, DI setup
├─ RunnerHostedService.cs  # Main coordinator
├─ Rpc/                    # JSON-RPC contracts & router
├─ Process/                # ConPTY, Pipes, Job Objects
├─ Interop/                # P/Invoke declarations
├─ IO/                     # Named Pipe server, NDJSON writer
├─ Etw/                    # ETW session (stub)
├─ Diagnostics/            # proc.inspect, dump, etc.
├─ Config/                 # Configuration
└─ Logging/                # Serilog setup
```

## RPC Methods

- `Runner.Start` - Launch process with ConPTY or pipes
- `Runner.KillTree` - Terminate process tree via Job Object
- `Runner.ResizePty` - Resize pseudo console
- `Runner.ListRuns` - Get active runs
- `Logs.GetRange` - Fetch log range
- `Diagnostics.Invoke` - Execute diagnostic action

## Deployment

The built executable is copied to `apps/desktop/resources/runner/` during `pnpm install` (see `apps/desktop/scripts/postinstall.ts`).
