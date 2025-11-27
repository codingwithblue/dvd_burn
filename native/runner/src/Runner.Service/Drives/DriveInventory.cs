using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Runner.Service.Drives;

/// <summary>
/// Optical drive inventory using Win32 APIs and Registry (no WMI)
/// </summary>
public sealed class DriveInventory
{
    private readonly ILogger<DriveInventory> _logger;

    public DriveInventory(ILogger<DriveInventory> logger)
    {
        _logger = logger;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern uint GetDriveType(string lpRootPathName);

    private const uint DRIVE_CDROM = 5;

    /// <summary>
    /// Get all optical drives using Win32 API
    /// </summary>
    public DriveInfo[] GetDrives()
    {
        _logger.LogInformation("=== DriveInventory.GetDrives() START (Win32 API) ===");
        var drives = new List<DriveInfo>();

        try
        {
            // Get all logical drives using .NET (fast, no WMI)
            var allDrives = System.IO.DriveInfo.GetDrives();
            _logger.LogInformation("Found {Count} total drives via DriveInfo.GetDrives()", allDrives.Length);

            foreach (var sysDrive in allDrives)
            {
                try
                {
                    _logger.LogDebug("Checking drive {Letter}: Type={Type}", sysDrive.Name, sysDrive.DriveType);

                    // Check if it's a CD-ROM using kernel32 GetDriveType (more reliable than DriveInfo.DriveType)
                    var driveType = GetDriveType(sysDrive.Name);

                    if (driveType == DRIVE_CDROM || sysDrive.DriveType == System.IO.DriveType.CDRom)
                    {
                        _logger.LogInformation("Found optical drive: {Letter}", sysDrive.Name);

                        var letter = sysDrive.Name.TrimEnd(':', '\\');

                        var driveInfo = new DriveInfo
                        {
                            Letter = letter,
                            Name = GetDriveName(letter) ?? $"Optical Drive ({letter}:)",
                            MediaLoaded = sysDrive.IsReady,
                            MediaPresent = sysDrive.IsReady,
                            VolumeMounted = sysDrive.IsReady,
                            TrayOpen = !sysDrive.IsReady,
                            DevicePath = sysDrive.Name,
                            Status = "idle",
                            Epoch = 0
                        };

                        // If media is loaded, get volume info
                        if (sysDrive.IsReady)
                        {
                            try
                            {
                                driveInfo.Label = sysDrive.VolumeLabel;
                                driveInfo.FileSystem = sysDrive.DriveFormat;
                                driveInfo.SizeGB = Math.Round(sysDrive.TotalSize / (1024.0 * 1024.0 * 1024.0), 2);
                                driveInfo.FreeGB = Math.Round(sysDrive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 2);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogDebug(ex, "Failed to get volume info for {Letter}", letter);
                            }
                        }

                        drives.Add(driveInfo);
                        _logger.LogInformation("Added drive {Letter}: Ready={Ready}", letter, sysDrive.IsReady);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to process drive {Name}", sysDrive.Name);
                }
            }

            _logger.LogInformation("=== DriveInventory.GetDrives() END - Found {Count} optical drives ===", drives.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enumerate drives");
        }

        return drives.ToArray();
    }

    /// <summary>
    /// Get friendly drive name from registry
    /// </summary>
    private string? GetDriveName(string driveLetter)
    {
        try
        {
            // Try to get friendly name from registry
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\cdrom\Enum");
            if (key != null)
            {
                var count = key.GetValue("Count") as int?;
                if (count.HasValue)
                {
                    for (int i = 0; i < count.Value; i++)
                    {
                        var deviceId = key.GetValue(i.ToString()) as string;
                        if (!string.IsNullOrEmpty(deviceId))
                        {
                            // Try to get friendly name
                            var friendlyName = GetDeviceFriendlyName(deviceId);
                            if (!string.IsNullOrEmpty(friendlyName))
                            {
                                return friendlyName;
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get drive name from registry for {Letter}", driveLetter);
        }

        return null;
    }

    /// <summary>
    /// Get device friendly name from registry
    /// </summary>
    private string? GetDeviceFriendlyName(string deviceId)
    {
        try
        {
            var registryPath = $@"SYSTEM\CurrentControlSet\Enum\{deviceId}";
            using var key = Registry.LocalMachine.OpenSubKey(registryPath);
            if (key != null)
            {
                var friendlyName = key.GetValue("FriendlyName") as string;
                if (!string.IsNullOrEmpty(friendlyName))
                {
                    return friendlyName;
                }

                var deviceDesc = key.GetValue("DeviceDesc") as string;
                if (!string.IsNullOrEmpty(deviceDesc))
                {
                    // DeviceDesc often has format "@file.dll,-123;Actual Name"
                    var parts = deviceDesc.Split(';');
                    return parts.Length > 1 ? parts[1] : deviceDesc;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get friendly name for device {DeviceId}", deviceId);
        }

        return null;
    }
}

/// <summary>
/// Drive information model
/// </summary>
public sealed class DriveInfo
{
    public string? Letter { get; set; }
    public string? Name { get; set; }
    public string? PnpId { get; set; }
    public bool? MediaLoaded { get; set; }
    public bool MediaPresent { get; set; }
    public bool VolumeMounted { get; set; }
    public bool TrayOpen { get; set; }
    public string? DevicePath { get; set; }
    public string? FileSystem { get; set; }
    public string? Label { get; set; }
    public double? SizeGB { get; set; }
    public double? FreeGB { get; set; }
    public string Status { get; set; } = "idle";
    public int Epoch { get; set; }
}
