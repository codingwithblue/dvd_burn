using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProcessHarness;

/// <summary>
/// Comprehensive process test harness that exercises various process creation patterns
/// </summary>
class Program
{
    static async Task<int> Main(string[] args)
    {
        Console.WriteLine("=== DVD Runner Process Test Harness ===");
        Console.WriteLine($"Main Process PID: {Environment.ProcessId}");
        Console.WriteLine($"Command line args: {string.Join(" ", args)}");
        Console.WriteLine();

        // Check for MakeMKV mode (spawn MakeMKV with hardcoded settings)
        if (args.Length > 0 && args[0] == "--makemkv")
        {
            return await RunMakeMKV();
        }

        if (args.Length > 0 && args[0] == "--child")
        {
            // Child process mode
            await RunChildProcess(args.Skip(1).ToArray());
            return 0;
        }

        // Main test orchestrator (original 8 tests)
        await RunAllTests();
        return 0;
    }

    static async Task RunAllTests()
    {
        Console.WriteLine("Starting comprehensive process tests...\n");

        // Test 1: Simple synchronous process
        await Test1_SimpleSyncProcess();

        // Test 2: Multiple concurrent children
        await Test2_MultipleConcurrentChildren();

        // Test 3: Nested process tree
        await Test3_NestedProcessTree();

        // Test 4: Process with output streams
        await Test4_OutputStreams();

        // Test 5: Long-running process
        await Test5_LongRunningProcess();

        // Test 6: Process that calls cmd.exe
        await Test6_CmdExeInvocation();

        // Test 7: Process that uses start command
        await Test7_StartCommand();

        // Test 8: PowerShell invocation
        await Test8_PowerShellInvocation();

        Console.WriteLine("\n=== All tests complete ===");
    }

    static async Task Test1_SimpleSyncProcess()
    {
        Console.WriteLine("[TEST 1] Simple synchronous process (git.exe)");

        var psi = new ProcessStartInfo
        {
            FileName = "git.exe",
            Arguments = "--version",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Console.WriteLine($"  Git version: {output.Trim()}");
            Console.WriteLine($"  Exit code: {process.ExitCode}");
        }
        Console.WriteLine();
    }

    static async Task Test2_MultipleConcurrentChildren()
    {
        Console.WriteLine("[TEST 2] Multiple concurrent children (3 parallel tasks)");

        var tasks = new List<Task>();
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            tasks.Add(Task.Run(async () =>
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c echo Child-{index} && ping 127.0.0.1 -n 2 > nul",
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                };

                using var process = Process.Start(psi);
                if (process != null)
                {
                    var output = await process.StandardOutput.ReadToEndAsync();
                    await process.WaitForExitAsync();
                    Console.WriteLine($"  Child-{index} completed: {output.Trim()}");
                }
            }));
        }

        await Task.WhenAll(tasks);
        Console.WriteLine();
    }

    static async Task Test3_NestedProcessTree()
    {
        Console.WriteLine("[TEST 3] Nested process tree (parent spawns child)");

        var currentExe = Environment.ProcessPath;
        var psi = new ProcessStartInfo
        {
            FileName = currentExe!,
            Arguments = "--child nested-child",
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Console.WriteLine($"  Child output:\n{output}");
        }
        Console.WriteLine();
    }

    static async Task Test4_OutputStreams()
    {
        Console.WriteLine("[TEST 4] Process with stdout and stderr");

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c echo STDOUT message && echo STDERR message 1>&2",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            var stdout = await process.StandardOutput.ReadToEndAsync();
            var stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Console.WriteLine($"  STDOUT: {stdout.Trim()}");
            Console.WriteLine($"  STDERR: {stderr.Trim()}");
        }
        Console.WriteLine();
    }

    static async Task Test5_LongRunningProcess()
    {
        Console.WriteLine("[TEST 5] Long-running process with periodic output");

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c for /L %i in (1,1,5) do @echo Tick %i && ping 127.0.0.1 -n 2 > nul",
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            Console.WriteLine("  Output:");
            while (!process.StandardOutput.EndOfStream)
            {
                var line = await process.StandardOutput.ReadLineAsync();
                if (line != null)
                    Console.WriteLine($"    {line}");
            }
            await process.WaitForExitAsync();
        }
        Console.WriteLine();
    }

    static async Task Test6_CmdExeInvocation()
    {
        Console.WriteLine("[TEST 6] Invoke process via cmd.exe /c");

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c git.exe --version",
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Console.WriteLine($"  Output: {output.Trim()}");
        }
        Console.WriteLine();
    }

    static async Task Test7_StartCommand()
    {
        Console.WriteLine("[TEST 7] Use 'start' command (detached process)");

        // Note: 'start' creates a detached process, so we can't capture its output easily
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c start /wait cmd.exe /c echo Started-via-start",
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            await process.WaitForExitAsync();
            Console.WriteLine($"  Start command completed (exit code: {process.ExitCode})");
        }
        Console.WriteLine();
    }

    static async Task Test8_PowerShellInvocation()
    {
        Console.WriteLine("[TEST 8] Invoke PowerShell command");

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -Command \"Write-Host 'Hello from PowerShell'; Get-Date\"",
            RedirectStandardOutput = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process != null)
        {
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Console.WriteLine($"  Output:\n{output}");
        }
        Console.WriteLine();
    }

    static async Task RunChildProcess(string[] args)
    {
        Console.WriteLine($"[CHILD] Child process running with args: {string.Join(" ", args)}");
        Console.WriteLine($"[CHILD] PID: {Environment.ProcessId}");

        if (args.Length > 0 && args[0] == "nested-child")
        {
            // This child spawns its own grandchild
            Console.WriteLine("[CHILD] Spawning grandchild process...");

            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c echo [GRANDCHILD] Hello from grandchild",
                RedirectStandardOutput = true,
                UseShellExecute = false
            };

            using var grandchild = Process.Start(psi);
            if (grandchild != null)
            {
                var output = await grandchild.StandardOutput.ReadToEndAsync();
                await grandchild.WaitForExitAsync();
                Console.WriteLine($"[CHILD] Grandchild output: {output.Trim()}");
            }
        }

        Console.WriteLine("[CHILD] Child process exiting");
    }

    static async Task<int> RunMakeMKV()
    {
        Console.WriteLine("[MAKEMKV] Starting MakeMKV rip test");
        Console.WriteLine("[MAKEMKV] Source: F: (DVD drive)");
        Console.WriteLine("[MAKEMKV] Destination: C:\\videos");
        Console.WriteLine();

        var makemkvPath = @"C:\Program Files (x86)\MakeMKV\makemkvcon.exe";

        if (!File.Exists(makemkvPath))
        {
            Console.WriteLine($"[MAKEMKV ERROR] MakeMKV not found at: {makemkvPath}");
            return 1;
        }

        // MakeMKV command: mkv disc:0 all C:\videos (rip all titles to C:\videos)
        // -r = robot mode (machine-readable output)
        // --progress=-same = progress messages to same stream as regular messages
        // --minlength=1200 = only rip titles 20+ minutes
        var psi = new ProcessStartInfo
        {
            FileName = makemkvPath,
            Arguments = "-r --progress=-same mkv disc:0 all \"C:\\videos\" --minlength=1200",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = @"C:\videos"
        };

        Console.WriteLine($"[MAKEMKV] Executing: {makemkvPath} {psi.Arguments}");
        Console.WriteLine();

        using var process = Process.Start(psi);
        if (process != null)
        {
            // Stream output in real-time
            var outputTask = Task.Run(async () =>
            {
                while (!process.StandardOutput.EndOfStream)
                {
                    var line = await process.StandardOutput.ReadLineAsync();
                    if (line != null)
                        Console.WriteLine($"[STDOUT] {line}");
                }
            });

            var errorTask = Task.Run(async () =>
            {
                while (!process.StandardError.EndOfStream)
                {
                    var line = await process.StandardError.ReadLineAsync();
                    if (line != null)
                        Console.WriteLine($"[STDERR] {line}");
                }
            });

            await Task.WhenAll(outputTask, errorTask);
            await process.WaitForExitAsync();

            Console.WriteLine();
            Console.WriteLine($"[MAKEMKV] Process exited with code: {process.ExitCode}");
            return process.ExitCode;
        }

        Console.WriteLine("[MAKEMKV ERROR] Failed to start process");
        return 1;
    }
}
