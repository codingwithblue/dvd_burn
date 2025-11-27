using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Runner.Service.Drives;

/// <summary>
/// Device change notifications using RegisterDeviceNotification
/// Listens for WM_DEVICECHANGE messages for optical drive events
/// </summary>
public sealed class DriveNotifications : IDisposable
{
    private readonly ILogger<DriveNotifications> _logger;
    private Thread? _messageThread;
    private IntPtr _hwnd;
    private IntPtr _notificationHandle;
    private bool _disposed;

    public event EventHandler<DriveChangeEventArgs>? DriveChanged;

    public DriveNotifications(ILogger<DriveNotifications> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Start listening for drive change notifications
    /// </summary>
    public void Start()
    {
        if (_messageThread != null)
        {
            _logger.LogWarning("Drive notifications already started");
            return;
        }

        _logger.LogInformation("Starting drive change notifications");

        _messageThread = new Thread(MessageLoop)
        {
            IsBackground = true,
            Name = "DriveNotifications"
        };
        _messageThread.Start();
    }

    /// <summary>
    /// Stop listening for drive change notifications
    /// </summary>
    public void Stop()
    {
        if (_messageThread == null)
        {
            return;
        }

        _logger.LogInformation("Stopping drive change notifications");

        // Post WM_QUIT to message loop
        if (_hwnd != IntPtr.Zero)
        {
            PostMessage(_hwnd, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }

        _messageThread.Join(TimeSpan.FromSeconds(5));
        _messageThread = null;
    }

    private void MessageLoop()
    {
        try
        {
            // Create a hidden message-only window
            var wc = new WNDCLASS
            {
                lpfnWndProc = WndProc,
                lpszClassName = "DriveNotificationWindow"
            };

            var atom = RegisterClass(ref wc);
            if (atom == 0)
            {
                _logger.LogError("Failed to register window class");
                return;
            }

            _hwnd = CreateWindowEx(
                0,
                wc.lpszClassName,
                "Drive Notifications",
                0,
                0, 0, 0, 0,
                HWND_MESSAGE,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero
            );

            if (_hwnd == IntPtr.Zero)
            {
                _logger.LogError("Failed to create message window");
                return;
            }

            _logger.LogDebug("Created message window: {Handle}", _hwnd);

            // Register for device notifications (all device interfaces)
            var dbi = new DEV_BROADCAST_DEVICEINTERFACE
            {
                dbcc_size = Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE>(),
                dbcc_devicetype = DBT_DEVTYP_DEVICEINTERFACE
            };

            _notificationHandle = RegisterDeviceNotification(
                _hwnd,
                ref dbi,
                DEVICE_NOTIFY_WINDOW_HANDLE | DEVICE_NOTIFY_ALL_INTERFACE_CLASSES
            );

            if (_notificationHandle == IntPtr.Zero)
            {
                _logger.LogWarning("Failed to register device notification");
            }
            else
            {
                _logger.LogInformation("Registered for device change notifications");
            }

            // Message loop
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0))
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            _logger.LogDebug("Message loop exited");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception in drive notification message loop");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_DEVICECHANGE)
        {
            HandleDeviceChange(wParam.ToInt32(), lParam);
        }

        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void HandleDeviceChange(int eventType, IntPtr lParam)
    {
        try
        {
            string eventName = eventType switch
            {
                DBT_DEVICEARRIVAL => "Arrival",
                DBT_DEVICEREMOVECOMPLETE => "Removal",
                DBT_DEVNODES_CHANGED => "DevNodesChanged",
                _ => $"Unknown({eventType})"
            };

            _logger.LogDebug("Device change event: {EventName}", eventName);

            // Try to get drive letter hint
            string? driveLetter = null;
            if (lParam != IntPtr.Zero)
            {
                var header = Marshal.PtrToStructure<DEV_BROADCAST_HDR>(lParam);
                if (header.dbch_devicetype == DBT_DEVTYP_VOLUME)
                {
                    var volume = Marshal.PtrToStructure<DEV_BROADCAST_VOLUME>(lParam);
                    driveLetter = GetDriveLetterFromMask(volume.dbcv_unitmask);
                }
            }

            // Raise event
            DriveChanged?.Invoke(this, new DriveChangeEventArgs
            {
                EventType = eventType,
                DriveLetter = driveLetter
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to handle device change event");
        }
    }

    private static string? GetDriveLetterFromMask(uint mask)
    {
        for (int i = 0; i < 26; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                return ((char)('A' + i)).ToString();
            }
        }
        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();

        if (_notificationHandle != IntPtr.Zero)
        {
            UnregisterDeviceNotification(_notificationHandle);
            _notificationHandle = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        _disposed = true;
    }

    #region P/Invoke Declarations

    private const uint WM_DEVICECHANGE = 0x0219;
    private const uint WM_QUIT = 0x0012;

    private const int DBT_DEVTYP_DEVICEINTERFACE = 0x00000005;
    private const int DBT_DEVTYP_VOLUME = 0x00000002;
    private const int DBT_DEVICEARRIVAL = 0x8000;
    private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
    private const int DBT_DEVNODES_CHANGED = 0x0007;

    private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;
    private const int DEVICE_NOTIFY_ALL_INTERFACE_CLASSES = 0x00000004;

    private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct WNDCLASS
    {
        public uint style;
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEV_BROADCAST_HDR
    {
        public int dbch_size;
        public int dbch_devicetype;
        public int dbch_reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEV_BROADCAST_DEVICEINTERFACE
    {
        public int dbcc_size;
        public int dbcc_devicetype;
        public int dbcc_reserved;
        public Guid dbcc_classguid;
        public short dbcc_name;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEV_BROADCAST_VOLUME
    {
        public int dbcv_size;
        public int dbcv_devicetype;
        public int dbcv_reserved;
        public uint dbcv_unitmask;
        public short dbcv_flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam
    );

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterDeviceNotification(
        IntPtr hRecipient,
        ref DEV_BROADCAST_DEVICEINTERFACE NotificationFilter,
        int Flags
    );

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterDeviceNotification(IntPtr Handle);

    #endregion
}

public sealed class DriveChangeEventArgs : EventArgs
{
    public int EventType { get; set; }
    public string? DriveLetter { get; set; }
}
