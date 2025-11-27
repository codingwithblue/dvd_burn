using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;
using Runner.Service.Config;
using Runner.Service.Interop;

namespace Runner.Service.Process;

/// <summary>
/// Process runner using ConPTY for interactive console support
/// </summary>
public sealed class RunnerConPty : IProcessRunner
{
    private readonly ILogger<RunnerConPty> _logger;
    private readonly AppConfig _config;
    private readonly string _runId;
    private nint _ptyHandle;
    private nint _processHandle;
    private int _pid;
    private SafeFileHandle? _outputPipe;
    private bool _disposed;

    public RunnerConPty(ILogger<RunnerConPty> logger, AppConfig config, string runId)
    {
        _logger = logger;
        _config = config;
        _runId = runId;
    }

    public string Mode => "conpty";

    public event EventHandler<OutputReceivedEventArgs>? OutputReceived;

    public async Task<int> StartAsync(
        string exe,
        string[] args,
        string? cwd,
        Dictionary<string, string>? env,
        CancellationToken ct)
    {
        _logger.LogInformation("Starting process with ConPTY: {Exe}", exe);

        // Create pipes for PTY I/O
        var secAttrs = new SECURITY_ATTRIBUTES
        {
            nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(),
            bInheritHandle = 1
        };

        if (!NativeMethods.CreatePipe(out var ptyInputRead, out var ptyInputWrite, ref secAttrs, 0))
            throw new InvalidOperationException("Failed to create PTY input pipe");

        if (!NativeMethods.CreatePipe(out var ptyOutputRead, out var ptyOutputWrite, ref secAttrs, 0))
        {
            ptyInputRead.Dispose();
            ptyInputWrite.Dispose();
            throw new InvalidOperationException("Failed to create PTY output pipe");
        }

        _outputPipe = ptyOutputRead;

        // Create pseudo console
        var size = new COORD(120, 30);
        var result = NativeMethods.CreatePseudoConsole(
            size,
            ptyInputRead,
            ptyOutputWrite,
            0,
            out _ptyHandle);

        ptyInputRead.Dispose();
        ptyOutputWrite.Dispose();

        if (result != 0)
        {
            _outputPipe.Dispose();
            ptyInputWrite.Dispose();
            throw new InvalidOperationException($"Failed to create pseudo console. HRESULT: {result:X}");
        }

        // Start process with PTY attached
        var commandLine = ArgBuilder.BuildCommandLine(exe, args);
        var startupInfo = new STARTUPINFOEX
        {
            StartupInfo = new STARTUPINFO
            {
                cb = Marshal.SizeOf<STARTUPINFOEX>()
            }
        };

        // Allocate attribute list
        nint size2 = nint.Zero;
        NativeMethods.InitializeProcThreadAttributeList(nint.Zero, 1, 0, ref size2);
        var attrList = Marshal.AllocHGlobal(size2);
        startupInfo.lpAttributeList = attrList;

        try
        {
            if (!NativeMethods.InitializeProcThreadAttributeList(attrList, 1, 0, ref size2))
                throw new InvalidOperationException("Failed to initialize proc thread attribute list");

            // Attach PTY
            var ptyPtr = Marshal.AllocHGlobal(nint.Size);
            Marshal.WriteIntPtr(ptyPtr, _ptyHandle);

            if (!NativeMethods.UpdateProcThreadAttribute(
                attrList,
                0,
                (nint)NativeMethods.PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE,
                ptyPtr,
                (nint)nint.Size,
                nint.Zero,
                nint.Zero))
            {
                Marshal.FreeHGlobal(ptyPtr);
                throw new InvalidOperationException("Failed to update proc thread attribute");
            }

            Marshal.FreeHGlobal(ptyPtr);

            // Create process
            var success = NativeMethods.CreateProcess(
                null,
                commandLine,
                nint.Zero,
                nint.Zero,
                true, // inheritHandles = true for ConPTY
                ProcessCreationFlags.EXTENDED_STARTUPINFO_PRESENT,
                nint.Zero,
                cwd,
                ref startupInfo,
                out var procInfo);

            if (!success)
            {
                var error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"Failed to create process. Error: {error}");
            }

            _processHandle = procInfo.hProcess;
            _pid = procInfo.dwProcessId;

            NativeMethods.CloseHandle(procInfo.hThread);

            _logger.LogInformation("Process started with PID {Pid}", _pid);

            // Start reading output
            _ = Task.Run(() => ReadOutputAsync(CancellationToken.None));

            return _pid;
        }
        finally
        {
            if (attrList != nint.Zero)
            {
                NativeMethods.DeleteProcThreadAttributeList(attrList);
                Marshal.FreeHGlobal(attrList);
            }
            ptyInputWrite.Dispose();
        }
    }

    private async Task ReadOutputAsync(CancellationToken ct)
    {
        if (_outputPipe == null)
            return;

        var buffer = new byte[4096];

        try
        {
            using var stream = new FileStream(_outputPipe, FileAccess.Read);
            while (!ct.IsCancellationRequested)
            {
                var read = await stream.ReadAsync(buffer, 0, buffer.Length, ct);
                if (read == 0)
                    break;

                var text = EncodingHelper.NormalizeToUtf8String(buffer.AsSpan(0, read).ToArray());
                OutputReceived?.Invoke(this, new OutputReceivedEventArgs
                {
                    Stream = "stdout",
                    Data = text,
                    Bytes = read
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading PTY output");
        }
    }

    public async Task<int> WaitForExitAsync(CancellationToken ct)
    {
        if (_processHandle == nint.Zero)
            return -1;

        await Task.Run(() =>
        {
            NativeMethods.WaitForSingleObject(_processHandle, NativeMethods.INFINITE);
        }, ct);

        NativeMethods.GetExitCodeProcess(_processHandle, out var exitCode);
        return (int)exitCode;
    }

    public void Kill()
    {
        if (_processHandle != nint.Zero)
        {
            _logger.LogInformation("Terminating process {Pid}", _pid);
            NativeMethods.TerminateProcess(_processHandle, 1);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _outputPipe?.Dispose();

        if (_ptyHandle != nint.Zero)
        {
            NativeMethods.ClosePseudoConsole(_ptyHandle);
            _ptyHandle = nint.Zero;
        }

        if (_processHandle != nint.Zero)
        {
            NativeMethods.CloseHandle(_processHandle);
            _processHandle = nint.Zero;
        }

        _disposed = true;
    }
}
