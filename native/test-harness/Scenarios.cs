// Scenarios.cs - Extended ProcessHarness test scenarios
// Covers edge cases: WOW64, GUI apps, detached processes, binary output, stress testing, etc.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ProcessHarness;

/// <summary>
/// Extended scenario pack for ProcessHarness testing
/// Exercises edge cases: architecture mixing, special process flags, binary I/O, stress tests
/// </summary>
internal static class ScenarioPack
{
    // ===== Entry point =====
    public static async Task<int> RunAsync(string[] args)
    {
        var (scenario, opts) = ParseArgs(args);

        Console.WriteLine($"[HARNESS] Running scenario: {scenario}");
        Console.WriteLine($"[HARNESS] PID: {Environment.ProcessId}");
        Console.WriteLine($"[HARNESS] Platform: {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine();

        // Handle --all flag to run all scenarios sequentially
        if (scenario.ToLowerInvariant() == "all")
        {
            return await RunAllScenarios(opts);
        }

        try
        {
            return scenario.ToLowerInvariant() switch
            {
                "wow64" => await Scenario_Wow64(opts),
                "gui" => await Scenario_Gui(opts),
                "detached" => await Scenario_Detached(opts),
                "new-console" => await Scenario_NewConsole(opts),
                "breakaway" => await Scenario_Breakaway(opts),
                "spinner" => await Scenario_Spinner(opts),
                "loud" => await Scenario_Loud(opts),
                "binary-stdout" => await Scenario_BinaryStdout(opts),
                "long-args" => await Scenario_LongArgs(opts),
                "nested" => await Scenario_Nested(opts),
                _ => throw new ArgumentException($"Unknown scenario: {scenario}")
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[HARNESS] ERROR: {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }

    private static async Task<int> RunAllScenarios(Opts opts)
    {
        var scenarios = new[]
        {
            "wow64",
            "spinner",
            "long-args",
            "detached",
            "new-console",
            "breakaway",
            "nested",
            "loud",          // Run loud near the end (it's verbose)
            "binary-stdout", // Run binary last (produces binary output)
            "gui"            // Run GUI last (visible window)
        };

        Console.WriteLine("=== Running All Scenarios ===");
        Console.WriteLine($"Total scenarios: {scenarios.Length}");
        Console.WriteLine();

        int passed = 0;
        int failed = 0;
        var results = new List<(string Scenario, int ExitCode, TimeSpan Duration)>();

        foreach (var scenario in scenarios)
        {
            Console.WriteLine($"\n{'=',-60}");
            Console.WriteLine($"[{passed + failed + 1}/{scenarios.Length}] Starting: {scenario}");
            Console.WriteLine($"{'=',-60}\n");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int exitCode;

            try
            {
                exitCode = scenario.ToLowerInvariant() switch
                {
                    "wow64" => await Scenario_Wow64(opts),
                    "gui" => await Scenario_Gui(opts),
                    "detached" => await Scenario_Detached(opts),
                    "new-console" => await Scenario_NewConsole(opts),
                    "breakaway" => await Scenario_Breakaway(opts),
                    "spinner" => await Scenario_Spinner(opts),
                    "loud" => await Scenario_Loud(opts),
                    "binary-stdout" => await Scenario_BinaryStdout(opts),
                    "long-args" => await Scenario_LongArgs(opts),
                    "nested" => await Scenario_Nested(opts),
                    _ => 1
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ERROR] {scenario} threw exception: {ex.Message}");
                exitCode = 1;
            }

            sw.Stop();
            results.Add((scenario, exitCode, sw.Elapsed));

            if (exitCode == 0)
            {
                passed++;
                Console.WriteLine($"\n✓ PASSED: {scenario} ({sw.Elapsed.TotalSeconds:F2}s)");
            }
            else
            {
                failed++;
                Console.WriteLine($"\n✗ FAILED: {scenario} (Exit: {exitCode}, {sw.Elapsed.TotalSeconds:F2}s)");
            }

            // Brief pause between scenarios
            await Task.Delay(500);
        }

        // Summary
        Console.WriteLine($"\n\n{'=',-60}");
        Console.WriteLine("=== All Scenarios Complete ===");
        Console.WriteLine($"{'=',-60}");
        Console.WriteLine($"Total:  {scenarios.Length}");
        Console.WriteLine($"Passed: {passed}");
        Console.WriteLine($"Failed: {failed}");
        Console.WriteLine();

        // Detailed results
        Console.WriteLine("Detailed Results:");
        Console.WriteLine($"{"-",-60}");
        foreach (var (scenario, exitCode, duration) in results)
        {
            var status = exitCode == 0 ? "PASS" : "FAIL";
            Console.WriteLine($"  {status,-6} {scenario,-20} {duration.TotalSeconds,6:F2}s  (exit: {exitCode})");
        }
        Console.WriteLine($"{"-",-60}");

        return failed > 0 ? 1 : 0;
    }

    // ===== Scenario Implementations =====

    /// <summary>
    /// TEST: WOW64 - Launch 32-bit cmd.exe from x64 host
    /// Validates: Architecture mixing, ETW parent/child mapping, pipe capture across bitness
    /// </summary>
    private static async Task<int> Scenario_Wow64(Opts opts)
    {
        Console.WriteLine("[SCENARIO] WOW64: Launching 32-bit cmd.exe from " + RuntimeInformation.ProcessArchitecture);

        var sysWow64 = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
        var exe = Path.Combine(sysWow64, "cmd.exe");

        if (!File.Exists(exe))
        {
            Console.WriteLine($"  SKIP: {exe} not found (not on 64-bit Windows?)");
            return 0;
        }

        var args = "/c echo WOW64_OK && ver && ping 127.0.0.1 -n 3 >nul && echo WOW64_DONE";

        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine($"  Args: {args}");

        var exitCode = await StartNormalAsync(exe, args, opts.Cwd);
        Console.WriteLine($"  Exit code: {exitCode}");
        return exitCode;
    }

    /// <summary>
    /// TEST: GUI - Launch GUI app with no console output
    /// Validates: No-console process handling, ETW tracking, job kill works on GUI apps
    /// </summary>
    private static async Task<int> Scenario_Gui(Opts opts)
    {
        Console.WriteLine("[SCENARIO] GUI: Launching notepad.exe (no console output expected)");

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine("  Note: GUI app will not produce console output");
        Console.WriteLine("  Validate: ETW sees start/stop, job kill works");

        // Start notepad without redirecting (it has no console output anyway)
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = false,
            WorkingDirectory = opts.Cwd ?? Environment.CurrentDirectory
        };

        using var process = Process.Start(psi);
        if (process == null)
        {
            Console.Error.WriteLine("  ERROR: Failed to start GUI process");
            return 1;
        }

        Console.WriteLine($"  Started: PID {process.Id}");
        Console.WriteLine("  Waiting 3 seconds, then killing...");

        await Task.Delay(3000);

        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            Console.WriteLine("  Killed GUI process");
        }

        await process.WaitForExitAsync();
        Console.WriteLine($"  Exit code: {process.ExitCode}");
        return 0;
    }

    /// <summary>
    /// TEST: DETACHED - Child with DETACHED_PROCESS flag
    /// Validates: Detached processes are seen by ETW but don't share console/handles
    /// </summary>
    private static async Task<int> Scenario_Detached(Opts opts)
    {
        Console.WriteLine("[SCENARIO] DETACHED: Spawning process with DETACHED_PROCESS + NEW_PROCESS_GROUP");

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        var args = "/c echo DETACHED_START && timeout /t 3 /nobreak >nul && echo DETACHED_END";

        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine("  Note: Output may not be visible (detached from console)");
        Console.WriteLine("  Validate: ETW sees process start/stop");

        var exitCode = StartWithFlags(
            exe, args, opts.Cwd,
            ProcessCreationFlags.DETACHED_PROCESS | ProcessCreationFlags.CREATE_NEW_PROCESS_GROUP
        );

        Console.WriteLine($"  Exit code: {exitCode}");
        return exitCode;
    }

    /// <summary>
    /// TEST: NEW_CONSOLE - Child gets its own console window
    /// Validates: CREATE_NEW_CONSOLE flag, ETW tracking, separate console behavior
    /// </summary>
    private static async Task<int> Scenario_NewConsole(Opts opts)
    {
        Console.WriteLine("[SCENARIO] NEW_CONSOLE: Spawning cmd.exe with CREATE_NEW_CONSOLE");

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        var args = "/c echo NEW_CONSOLE_WINDOW && ping 127.0.0.1 -n 4 >nul && echo CLOSING";

        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine("  Note: New console window will appear briefly");
        Console.WriteLine("  Validate: ETW sees process, separate window created");

        var exitCode = StartWithFlags(exe, args, opts.Cwd, ProcessCreationFlags.CREATE_NEW_CONSOLE);

        Console.WriteLine($"  Exit code: {exitCode}");
        return exitCode;
    }

    /// <summary>
    /// TEST: BREAKAWAY - Child tries to escape job object
    /// Validates: CREATE_BREAKAWAY_FROM_JOB flag, job adoption failure handling
    /// </summary>
    private static async Task<int> Scenario_Breakaway(Opts opts)
    {
        Console.WriteLine("[SCENARIO] BREAKAWAY: Child attempting job breakaway");

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        var args = "/c echo BREAKAWAY_ATTEMPT && ping 127.0.0.1 -n 3 >nul";

        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine("  Note: Child requests to escape job (may fail if parent job doesn't allow it)");
        Console.WriteLine("  Validate: Log shows adoption failure or success");

        var exitCode = StartWithFlags(
            exe, args, opts.Cwd,
            ProcessCreationFlags.CREATE_NEW_CONSOLE | ProcessCreationFlags.CREATE_BREAKAWAY_FROM_JOB
        );

        Console.WriteLine($"  Exit code: {exitCode}");
        return exitCode;
    }

    /// <summary>
    /// TEST: SPINNER - Interactive progress with carriage returns (\r)
    /// Validates: ConPTY handles \r updates smoothly, no "burst buffering"
    /// </summary>
    private static async Task<int> Scenario_Spinner(Opts opts)
    {
        Console.WriteLine("[SCENARIO] SPINNER: Interactive progress with \\r updates");
        Console.WriteLine("  Duration: ~8 seconds");
        Console.WriteLine("  Validate: ConPTY shows smooth incremental updates");
        Console.WriteLine();

        var sw = Stopwatch.StartNew();
        var frames = "|/-\\";
        int frameIndex = 0;

        while (sw.Elapsed < TimeSpan.FromSeconds(8))
        {
            var pct = (int)(sw.Elapsed.TotalSeconds / 8.0 * 100);
            var bar = new string('=', Math.Min(pct / 2, 50)) + new string('.', Math.Max(0, 50 - pct / 2));

            Console.Write($"\r  [{frames[frameIndex++ % frames.Length]}] Progress: [{bar}] {pct,3}%");
            Console.Out.Flush();

            await Task.Delay(80);
        }

        Console.WriteLine("\r  [✓] Progress: [" + new string('=', 50) + "] 100%");
        Console.WriteLine("\n[SCENARIO] SPINNER complete");
        return 0;
    }

    /// <summary>
    /// TEST: LOUD - Extremely high-volume stdout/stderr output
    /// Validates: No deadlocks, back-pressure handling, UI batching/omission markers
    /// </summary>
    private static async Task<int> Scenario_Loud(Opts opts)
    {
        Console.WriteLine("[SCENARIO] LOUD: High-volume stdout/stderr stress test");
        Console.WriteLine("  Writing ~200,000 lines rapidly...");
        Console.WriteLine("  Validate: No deadlocks, batching works, omission markers appear");
        Console.WriteLine();

        var payload = new string('X', 200);
        var sw = Stopwatch.StartNew();

        for (int i = 0; i < 200_000; i++)
        {
            Console.WriteLine($"STDOUT-{i:D7} {payload}");

            if (i % 3 == 0)
                Console.Error.WriteLine($"STDERR-{i:D7} {payload}");

            // Progress marker every 20k lines
            if (i > 0 && i % 20_000 == 0)
            {
                var elapsed = sw.Elapsed.TotalSeconds;
                var rate = i / elapsed;
                Console.WriteLine($"[PROGRESS] {i} lines in {elapsed:F2}s ({rate:F0} lines/sec)");
            }
        }

        sw.Stop();
        Console.WriteLine();
        Console.WriteLine($"[SCENARIO] LOUD complete: 200,000 lines in {sw.Elapsed.TotalSeconds:F2}s");
        Console.WriteLine($"  Average rate: {200_000 / sw.Elapsed.TotalSeconds:F0} lines/sec");
        return 0;
    }

    /// <summary>
    /// TEST: BINARY_STDOUT - Non-UTF8 and binary data to stdout
    /// Validates: UTF-8 normalization, no crashes on invalid bytes, transcode handling
    /// </summary>
    private static async Task<int> Scenario_BinaryStdout(Opts opts)
    {
        Console.WriteLine("[SCENARIO] BINARY_STDOUT: Writing binary data to stdout");
        Console.WriteLine("  Writing 1 MB of random bytes...");
        Console.WriteLine("  Validate: No crashes, UTF-8 normalization works");
        Console.WriteLine();

        // Write text markers to stderr so we can verify stream separation
        Console.Error.WriteLine("[STDERR] Binary test START");

        var stdout = Console.OpenStandardOutput();
        var random = new Random(42);
        var buffer = new byte[4096];

        for (int chunk = 0; chunk < 256; chunk++)
        {
            random.NextBytes(buffer);
            await stdout.WriteAsync(buffer, 0, buffer.Length);

            if (chunk % 64 == 0)
                Console.Error.WriteLine($"[STDERR] Binary chunk {chunk}/256");
        }

        await stdout.FlushAsync();
        Console.Error.WriteLine("[STDERR] Binary test END");

        Console.WriteLine(); // Back to text mode
        Console.WriteLine("[SCENARIO] BINARY_STDOUT complete: 1 MB written");
        return 0;
    }

    /// <summary>
    /// TEST: LONG_ARGS - Extremely long command-line arguments
    /// Validates: CreateProcessW argument builder, quoting, no overflow/truncation
    /// </summary>
    private static async Task<int> Scenario_LongArgs(Opts opts)
    {
        Console.WriteLine("[SCENARIO] LONG_ARGS: Testing extremely long command-line arguments");

        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        var sb = new StringBuilder("/c echo LONG_ARGS_TEST && echo ARG_COUNT=500 && echo ");

        // Add 500 arguments, each ~50 chars (total ~25KB argument string)
        for (int i = 0; i < 500; i++)
        {
            sb.Append($"\"ARG_{i}_{new string('A', 40)}\" ");
        }

        sb.Append("&& echo LONG_ARGS_DONE");

        Console.WriteLine($"  Exe: {exe}");
        Console.WriteLine($"  Args length: {sb.Length} chars");
        Console.WriteLine("  Validate: All arguments passed correctly, no truncation");

        var exitCode = await StartNormalAsync(exe, sb.ToString(), opts.Cwd);

        Console.WriteLine($"  Exit code: {exitCode}");
        return exitCode;
    }

    /// <summary>
    /// TEST: NESTED - Complex multi-level process tree
    /// Validates: Tree visualization, grandchild tracking, mixed process types
    /// </summary>
    private static async Task<int> Scenario_Nested(Opts opts)
    {
        Console.WriteLine("[SCENARIO] NESTED: Multi-level process tree");
        Console.WriteLine("  Creating: Parent → Child (new console) → Grandchild (cmd)");
        Console.WriteLine("  Validate: ETW sees all levels, process tree UI shows hierarchy");
        Console.WriteLine();

        var self = Environment.ProcessPath!;

        // Spawn child with new console
        Console.WriteLine("[PARENT] Spawning child with --scenario new-console...");
        var childTask = Task.Run(async () =>
        {
            var psi = new ProcessStartInfo(self, "--scenario new-console --no-wait")
            {
                UseShellExecute = false,
                WorkingDirectory = opts.Cwd ?? Environment.CurrentDirectory
            };

            using var child = Process.Start(psi);
            if (child != null)
            {
                Console.WriteLine($"[PARENT] Child started: PID {child.Id}");
                await child.WaitForExitAsync();
            }
        });

        await Task.Delay(1000); // Stagger spawns

        // Spawn grandchild via cmd.exe
        Console.WriteLine("[PARENT] Spawning grandchild via cmd.exe...");
        var grandTask = Task.Run(async () =>
        {
            var psi = new ProcessStartInfo("cmd.exe", "/c echo GRANDCHILD && ping 127.0.0.1 -n 3 >nul")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                WorkingDirectory = opts.Cwd ?? Environment.CurrentDirectory
            };

            using var grand = Process.Start(psi);
            if (grand != null)
            {
                Console.WriteLine($"[PARENT] Grandchild started: PID {grand.Id}");
                var output = await grand.StandardOutput.ReadToEndAsync();
                await grand.WaitForExitAsync();
                Console.WriteLine($"[PARENT] Grandchild output: {output.Trim()}");
            }
        });

        await Task.WhenAll(childTask, grandTask);

        Console.WriteLine();
        Console.WriteLine("[SCENARIO] NESTED complete");
        return 0;
    }

    // ===== Helper Methods =====

    private static async Task<int> StartNormalAsync(string exe, string? args, string? cwd, bool wait = true)
    {
        var psi = new ProcessStartInfo(exe, args ?? "")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = cwd ?? Environment.CurrentDirectory
        };

        using var process = Process.Start(psi);
        if (process == null)
            throw new InvalidOperationException("Failed to start process");

        if (wait)
        {
            // Stream output in real-time
            var outputTask = Task.Run(async () =>
            {
                while (!process.StandardOutput.EndOfStream)
                {
                    var line = await process.StandardOutput.ReadLineAsync();
                    if (line != null)
                        Console.WriteLine($"  [OUT] {line}");
                }
            });

            var errorTask = Task.Run(async () =>
            {
                while (!process.StandardError.EndOfStream)
                {
                    var line = await process.StandardError.ReadLineAsync();
                    if (line != null)
                        Console.Error.WriteLine($"  [ERR] {line}");
                }
            });

            await Task.WhenAll(outputTask, errorTask);
            await process.WaitForExitAsync();
            return process.ExitCode;
        }

        return process.Id;
    }

    private static int StartWithFlags(string exe, string? args, string? cwd, ProcessCreationFlags flags)
    {
        var si = new STARTUPINFO { cb = (uint)Marshal.SizeOf<STARTUPINFO>() };

        var cmdLine = BuildCommandLine(exe, args);
        var dir = string.IsNullOrEmpty(cwd) ? null : cwd;

        bool success = CreateProcessW(
            lpApplicationName: exe,
            lpCommandLine: cmdLine,
            lpProcessAttributes: IntPtr.Zero,
            lpThreadAttributes: IntPtr.Zero,
            bInheritHandles: false,
            dwCreationFlags: flags | ProcessCreationFlags.CREATE_UNICODE_ENVIRONMENT,
            lpEnvironment: IntPtr.Zero,
            lpCurrentDirectory: dir,
            lpStartupInfo: ref si,
            lpProcessInformation: out var pi
        );

        if (!success)
        {
            var error = Marshal.GetLastWin32Error();
            throw new Win32Exception(error, $"CreateProcessW failed with error {error}");
        }

        using var hProcess = new SafeHandleWrapper(pi.hProcess);
        using var hThread = new SafeHandleWrapper(pi.hThread);

        Console.WriteLine($"  Started: PID {pi.dwProcessId}");
        Console.WriteLine($"  Flags: {flags}");

        // Wait for process to complete
        WaitForSingleObject(pi.hProcess, 10000); // 10 second timeout

        GetExitCodeProcess(pi.hProcess, out uint exitCode);
        return unchecked((int)exitCode);
    }

    private static string BuildCommandLine(string exe, string? args)
    {
        var sb = new StringBuilder();
        sb.Append('"').Append(exe.Replace("\"", "\\\"")).Append('"');
        if (!string.IsNullOrWhiteSpace(args))
            sb.Append(' ').Append(args);
        return sb.ToString();
    }

    // ===== Argument Parsing =====

    private static (string Scenario, Opts Opts) ParseArgs(string[] args)
    {
        string scenario = "";
        var opts = new Opts();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg.ToLowerInvariant())
            {
                case "--scenario" when i + 1 < args.Length:
                    scenario = args[++i];
                    break;
                case "--cwd" when i + 1 < args.Length:
                    opts.Cwd = args[++i];
                    break;
                case "--no-wait":
                    opts.NoWait = true;
                    break;
                case "--help":
                case "-h":
                    PrintHelp();
                    Environment.Exit(0);
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(scenario))
        {
            Console.Error.WriteLine("ERROR: --scenario is required");
            PrintHelp();
            Environment.Exit(2);
        }

        return (scenario, opts);
    }

    private static void PrintHelp()
    {
        Console.WriteLine(@"
ProcessHarness Scenario Pack - Extended Test Suite

Usage:
  ProcessHarness.exe --scenario <name> [options]

Scenarios:
  all             Run ALL scenarios sequentially (recommended for full test)
  wow64           Launch 32-bit child from 64-bit host (architecture mixing)
  gui             Start GUI app (notepad.exe) with no console output
  detached        DETACHED_PROCESS + NEW_PROCESS_GROUP flags
  new-console     CREATE_NEW_CONSOLE (new window)
  breakaway       CREATE_BREAKAWAY_FROM_JOB (escape job object)
  spinner         Interactive progress with \r (carriage return) updates
  loud            Stress test: 200k lines rapidly to stdout/stderr
  binary-stdout   Binary data to stdout (UTF-8 normalization test)
  long-args       Extremely long command-line arguments (~25KB)
  nested          Multi-level process tree (parent → child → grandchild)

Options:
  --cwd <path>    Working directory for spawned processes
  --no-wait       Don't wait for child (for nested tests)
  --help, -h      Show this help message

Examples:
  ProcessHarness.exe --scenario all                    (run all scenarios)
  ProcessHarness.exe --scenario wow64                  (single scenario)
  ProcessHarness.exe --scenario spinner
  ProcessHarness.exe --scenario loud
  ProcessHarness.exe --scenario nested --cwd C:\Temp
");
    }

    private class Opts
    {
        public string? Cwd { get; set; }
        public bool NoWait { get; set; }
    }

    // ===== P/Invoke Declarations =====

    [Flags]
    private enum ProcessCreationFlags : uint
    {
        NONE = 0,
        CREATE_BREAKAWAY_FROM_JOB = 0x01000000,
        CREATE_NEW_CONSOLE = 0x00000010,
        CREATE_NEW_PROCESS_GROUP = 0x00000200,
        DETACHED_PROCESS = 0x00000008,
        CREATE_UNICODE_ENVIRONMENT = 0x00000400,
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public uint cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public uint dwX;
        public uint dwY;
        public uint dwXSize;
        public uint dwYSize;
        public uint dwXCountChars;
        public uint dwYCountChars;
        public uint dwFillAttribute;
        public uint dwFlags;
        public ushort wShowWindow;
        public ushort cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(
        string? lpApplicationName,
        string? lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool bInheritHandles,
        ProcessCreationFlags dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    private sealed class SafeHandleWrapper : IDisposable
    {
        private IntPtr _handle;

        public SafeHandleWrapper(IntPtr handle)
        {
            _handle = handle;
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }
}
