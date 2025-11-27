using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

namespace Runner.Service.Drives;

/// <summary>
/// Eject optical drive using Windows IOCTL
/// Same approach as Windows Explorer eject
/// </summary>
public sealed class DriveEject
{
    private readonly ILogger<DriveEject> _logger;
    private readonly DriveInventory _driveInventory;

    public DriveEject(ILogger<DriveEject> logger, DriveInventory driveInventory)
    {
        _logger = logger;
        _driveInventory = driveInventory;
    }

    /// <summary>
    /// Attempt to eject the specified drive
    /// </summary>
    /// <param name="driveLetter">Drive letter (e.g., "D")</param>
    /// <returns>True if ejected successfully</returns>
    public EjectResult Eject(string driveLetter)
    {
        if (string.IsNullOrEmpty(driveLetter))
        {
            return new EjectResult { Success = false, Error = "Drive letter is required" };
        }

        var letter = driveLetter.Trim().ToUpper();
        if (letter.Length > 1)
        {
            letter = letter.Substring(0, 1);
        }

        var devicePath = $"\\\\.\\{letter}:";

        _logger.LogInformation("Attempting to eject drive {Letter} via IOCTL", letter);

        try
        {
            // Step 1: Open device handle
            var handle = CreateFile(
                devicePath,
                GENERIC_READ | GENERIC_WRITE,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                0,
                IntPtr.Zero
            );

            if (handle.IsInvalid)
            {
                var error = Marshal.GetLastWin32Error();
                _logger.LogWarning("Failed to open device {Path}, error: {Error}", devicePath, error);
                return new EjectResult { Success = false, Error = $"Failed to open device: {error}" };
            }

            using (handle)
            {
                uint bytesReturned = 0;

                // Step 2: Lock volume
                _logger.LogDebug("Locking volume {Letter}", letter);
                if (!DeviceIoControl(
                    handle,
                    FSCTL_LOCK_VOLUME,
                    IntPtr.Zero, 0,
                    IntPtr.Zero, 0,
                    ref bytesReturned,
                    IntPtr.Zero))
                {
                    _logger.LogWarning("Failed to lock volume {Letter}", letter);
                    // Continue anyway - not critical
                }

                // Step 3: Dismount volume
                _logger.LogDebug("Dismounting volume {Letter}", letter);
                if (!DeviceIoControl(
                    handle,
                    FSCTL_DISMOUNT_VOLUME,
                    IntPtr.Zero, 0,
                    IntPtr.Zero, 0,
                    ref bytesReturned,
                    IntPtr.Zero))
                {
                    _logger.LogWarning("Failed to dismount volume {Letter}", letter);
                    // Continue anyway
                }

                // Step 4: Eject media
                _logger.LogDebug("Ejecting media from drive {Letter}", letter);
                if (!DeviceIoControl(
                    handle,
                    IOCTL_STORAGE_EJECT_MEDIA,
                    IntPtr.Zero, 0,
                    IntPtr.Zero, 0,
                    ref bytesReturned,
                    IntPtr.Zero))
                {
                    var error = Marshal.GetLastWin32Error();
                    _logger.LogError("Failed to eject media from drive {Letter}, error: {Error}", letter, error);
                    return new EjectResult { Success = false, Error = $"IOCTL_STORAGE_EJECT_MEDIA failed: {error}" };
                }

                _logger.LogInformation("Successfully ejected drive {Letter}", letter);
                return new EjectResult { Success = true };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception during eject of drive {Letter}", letter);
            return new EjectResult { Success = false, Error = ex.Message };
        }
    }

    /// <summary>
    /// Verify eject by checking if media is present
    /// </summary>
    public VerifyResult Verify(string driveLetter)
    {
        try
        {
            var drives = _driveInventory.GetDrives();
            var drive = drives.FirstOrDefault(d => d.Letter?.Equals(driveLetter, StringComparison.OrdinalIgnoreCase) == true);

            if (drive == null)
            {
                return new VerifyResult
                {
                    TrayOpen = true,
                    MediaPresent = false,
                    VolumeMounted = false
                };
            }

            return new VerifyResult
            {
                TrayOpen = !drive.MediaLoaded ?? false,
                MediaPresent = drive.MediaPresent,
                VolumeMounted = drive.VolumeMounted
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to verify eject for drive {Letter}", driveLetter);
            return new VerifyResult
            {
                TrayOpen = true,
                MediaPresent = false,
                VolumeMounted = false
            };
        }
    }

    #region P/Invoke Declarations

    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;

    private const uint FSCTL_LOCK_VOLUME = 0x00090018;
    private const uint FSCTL_DISMOUNT_VOLUME = 0x00090020;
    private const uint IOCTL_STORAGE_EJECT_MEDIA = 0x002D4808;
    private const uint IOCTL_STORAGE_LOAD_MEDIA = 0x002D480C;

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        uint nInBufferSize,
        IntPtr lpOutBuffer,
        uint nOutBufferSize,
        ref uint lpBytesReturned,
        IntPtr lpOverlapped
    );

    #endregion
}

public sealed class EjectResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
}

public sealed class VerifyResult
{
    public bool TrayOpen { get; set; }
    public bool MediaPresent { get; set; }
    public bool VolumeMounted { get; set; }
}
