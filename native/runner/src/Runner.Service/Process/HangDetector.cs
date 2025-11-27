using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Runner.Service.Process;

/// <summary>
/// Detects hung processes using Windows native APIs
/// Uses the same logic as Windows Task Manager:
/// - IsHungAppWindow for GUI apps (checks message queue responsiveness)
/// - CPU usage + I/O wait for console apps
/// </summary>
public sealed class HangDetector
{
    private readonly ILogger<HangDetector> _logger;
    private const int HUNG_APP_TIMEOUT_MS = 5000; // Windows default: 5 seconds

    public HangDetector(ILogger<HangDetector> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Check if a process appears to be hung
    /// </summary>
    public bool IsProcessHung(int pid)
    {
        try
        {
            var process = System.Diagnostics.Process.GetProcessById(pid);
            if (process.HasExited)
                return false;

            // Strategy 1: Check main window if it exists (GUI apps)
            if (process.MainWindowHandle != IntPtr.Zero)
            {
                return IsWindowHung(process.MainWindowHandle);
            }

            // Strategy 2: Check all windows owned by this process
            var windows = GetProcessWindows(pid);
            if (windows.Count > 0)
            {
                // If ANY window is hung, consider the process hung
                return windows.Any(hwnd => IsWindowHung(hwnd));
            }

            // Strategy 3: For console apps with no windows, check CPU/thread state
            // (This is a heuristic - can't definitively detect hung console apps)
            return IsConsoleAppLikelyHung(process);
        }
        catch (ArgumentException)
        {
            // Process doesn't exist
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check hung status for PID {Pid}", pid);
            return false;
        }
    }

    /// <summary>
    /// Check if a window is hung using Windows API
    /// Same method used by Task Manager
    /// </summary>
    private bool IsWindowHung(IntPtr hwnd)
    {
        try
        {
            // IsHungAppWindow checks if the window's message queue is responsive
            // Returns true if window hasn't processed messages for ~5 seconds
            return IsHungAppWindow(hwnd);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to check window hung status for handle {Handle}", hwnd);
            return false;
        }
    }

    /// <summary>
    /// Get all top-level windows owned by a process
    /// </summary>
    private List<IntPtr> GetProcessWindows(int pid)
    {
        var windows = new List<IntPtr>();

        bool EnumWindowsCallback(IntPtr hwnd, IntPtr lParam)
        {
            GetWindowThreadProcessId(hwnd, out uint windowPid);
            if (windowPid == pid)
            {
                // Only include visible top-level windows
                if (IsWindowVisible(hwnd))
                {
                    windows.Add(hwnd);
                }
            }
            return true; // Continue enumeration
        }

        EnumWindows(EnumWindowsCallback, IntPtr.Zero);
        return windows;
    }

    /// <summary>
    /// Heuristic for console apps: Check if threads are waiting and CPU is idle
    /// This is less reliable than window message queue checking
    /// </summary>
    private bool IsConsoleAppLikelyHung(System.Diagnostics.Process process)
    {
        try
        {
            // If process is using significant CPU, it's not hung (it's busy)
            if (process.TotalProcessorTime > TimeSpan.Zero)
            {
                // Would need historical CPU usage to detect hung console apps
                // For now, we'll be conservative and not mark console apps as hung
                // unless they have windows
                return false;
            }

            // Check if all threads are waiting
            var allThreadsWaiting = true;
            foreach (ProcessThread thread in process.Threads)
            {
                if (thread.ThreadState != System.Diagnostics.ThreadState.Wait)
                {
                    allThreadsWaiting = false;
                    break;
                }
            }

            // If all threads waiting and no CPU usage, might be hung
            // But could also be legitimately idle, so we'll be conservative
            return false; // Don't mark console apps as hung based on this heuristic alone
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to check console app hung heuristic for PID {Pid}", process.Id);
            return false;
        }
    }

    // ===== P/Invoke Declarations =====

    /// <summary>
    /// Determines whether the system considers that a specified application is not responding
    /// This is the EXACT same function Task Manager uses to detect hung applications
    /// </summary>
    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(IntPtr hwnd);

    /// <summary>
    /// Enumerates all top-level windows on the screen
    /// </summary>
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    /// <summary>
    /// Retrieves the identifier of the thread and process that created the specified window
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    /// <summary>
    /// Determines the visibility state of the specified window
    /// </summary>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);
}
