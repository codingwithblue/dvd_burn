using System.Management;
using Microsoft.Extensions.Logging;

namespace Runner.Service.Drives;

/// <summary>
/// Drive diagnostics for detecting performance issues
/// Detects PIO mode, transfer mode, and other drive health indicators
/// </summary>
public sealed class DriveDiagnostics
{
    private readonly ILogger<DriveDiagnostics> _logger;

    public DriveDiagnostics(ILogger<DriveDiagnostics> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Get diagnostic information for a drive
    /// </summary>
    /// <param name="driveLetter">Drive letter (e.g., "D")</param>
    /// <returns>Drive diagnostic information</returns>
    public DriveDiagnosticInfo GetDriveDiagnostics(string driveLetter)
    {
        var info = new DriveDiagnosticInfo
        {
            DriveLetter = driveLetter,
            IsHealthy = true
        };

        try
        {
            // Get the PNP ID for this drive letter first
            string? pnpId = GetPnpIdForDrive(driveLetter);
            if (pnpId == null)
            {
                _logger.LogWarning("Could not find PNP ID for drive {Letter}", driveLetter);
                info.IsHealthy = false;
                info.WarningMessage = "Drive not found";
                return info;
            }

            // Query IDE controller for this device
            var ideChannel = GetIdeChannelInfo(pnpId);
            if (ideChannel != null)
            {
                info.TransferMode = ideChannel.TransferMode;
                info.TransferModeCurrent = ideChannel.CurrentTransferMode;
                info.IsUsingPioMode = IsPioMode(ideChannel.CurrentTransferMode);
                info.IdeChannelNumber = ideChannel.ChannelNumber;
                info.ControllerName = ideChannel.ControllerName;

                // Determine if this is a problem
                if (info.IsUsingPioMode)
                {
                    info.IsHealthy = false;
                    info.WarningMessage = $"Drive is in PIO mode ({info.TransferModeCurrent}). This will cause extremely slow rips (1-2 MB/s). Reboot or reinstall IDE channel driver to fix.";
                    _logger.LogWarning("Drive {Letter} is in PIO mode: {Mode}", driveLetter, info.TransferModeCurrent);
                }
                else if (info.TransferModeCurrent?.Contains("DMA", StringComparison.OrdinalIgnoreCase) == true)
                {
                    info.IsHealthy = true;
                    _logger.LogDebug("Drive {Letter} is using DMA mode: {Mode}", driveLetter, info.TransferModeCurrent);
                }
            }

            // Get drive speed capability
            var driveSpeed = GetDriveMaxSpeed(driveLetter);
            if (driveSpeed != null)
            {
                info.MaxReadSpeedKBps = driveSpeed.MaxReadSpeedKBps;
                info.MaxWriteSpeedKBps = driveSpeed.MaxWriteSpeedKBps;
            }

            // Get error rate if available
            var errorRate = GetDriveErrorRate(driveLetter);
            if (errorRate.HasValue && errorRate.Value > 0)
            {
                info.ErrorRate = errorRate.Value;
                if (errorRate.Value > 100)
                {
                    info.IsHealthy = false;
                    info.WarningMessage = (info.WarningMessage ?? "") + $" High error rate detected ({errorRate.Value} errors). Disc may be dirty or damaged.";
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get diagnostics for drive {Letter}", driveLetter);
            info.IsHealthy = false;
            info.WarningMessage = $"Diagnostics failed: {ex.Message}";
        }

        return info;
    }

    /// <summary>
    /// Get PNP device ID for a drive letter
    /// </summary>
    private string? GetPnpIdForDrive(string driveLetter)
    {
        try
        {
            var query = $"SELECT PNPDeviceID FROM Win32_CDROMDrive WHERE Drive = '{driveLetter}:'";
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            foreach (ManagementObject drive in results)
            {
                return drive["PNPDeviceID"]?.ToString();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get PNP ID for drive {Letter}", driveLetter);
        }

        return null;
    }

    /// <summary>
    /// Get IDE channel information for a device
    /// </summary>
    private IdeChannelInfo? GetIdeChannelInfo(string pnpId)
    {
        try
        {
            // Query Win32_IDEController and Win32_IDEControllerDevice to find the channel
            // This is complex because we need to traverse the device tree

            // First, find the IDE controller associated with this device
            var query = @"SELECT * FROM Win32_SCSIController";
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            foreach (ManagementObject controller in results)
            {
                // For each controller, check its devices
                var controllerPath = controller.Path.Path;
                var deviceQuery = $"ASSOCIATORS OF {{{controllerPath}}} WHERE AssocClass = Win32_SCSIControllerDevice";

                using var deviceSearcher = new ManagementObjectSearcher(deviceQuery);
                using var deviceResults = deviceSearcher.Get();

                foreach (ManagementObject device in deviceResults)
                {
                    var devicePnpId = device["PNPDeviceID"]?.ToString();
                    if (devicePnpId?.Equals(pnpId, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        // Found the controller for this device
                        // Now query the IDE channel properties
                        return GetChannelProperties(controller);
                    }
                }
            }

            // Fallback: Try Win32_PnPEntity to get parent IDE channel
            return GetIdeChannelFromPnP(pnpId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get IDE channel info for PNP {PnpId}", pnpId);
        }

        return null;
    }

    /// <summary>
    /// Get IDE channel from PnP device tree
    /// </summary>
    private IdeChannelInfo? GetIdeChannelFromPnP(string pnpId)
    {
        try
        {
            // Look for Win32_IDEController via device relationships
            var query = "SELECT * FROM Win32_IDEController";
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            foreach (ManagementObject controller in results)
            {
                var info = GetChannelProperties(controller);
                if (info != null)
                {
                    return info;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not find IDE channel via PnP for {PnpId}", pnpId);
        }

        return null;
    }

    /// <summary>
    /// Extract channel properties from controller
    /// </summary>
    private IdeChannelInfo? GetChannelProperties(ManagementObject controller)
    {
        try
        {
            // Try to get DeviceID which may contain channel info
            var deviceId = controller["DeviceID"]?.ToString();
            var name = controller["Name"]?.ToString() ?? controller["Caption"]?.ToString();
            var status = controller["Status"]?.ToString();

            // Parse channel number from DeviceID if available
            int? channelNumber = null;
            if (deviceId?.Contains("Channel", StringComparison.OrdinalIgnoreCase) == true)
            {
                // Try to extract channel number (e.g., "IDE Channel 0")
                var match = System.Text.RegularExpressions.Regex.Match(deviceId, @"Channel\s+(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (match.Success && int.TryParse(match.Groups[1].Value, out var num))
                {
                    channelNumber = num;
                }
            }

            return new IdeChannelInfo
            {
                ControllerName = name,
                ChannelNumber = channelNumber,
                TransferMode = "Unknown",
                CurrentTransferMode = status ?? "Unknown"
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to extract channel properties");
        }

        return null;
    }

    /// <summary>
    /// Get drive maximum speed
    /// </summary>
    private DriveSpeedInfo? GetDriveMaxSpeed(string driveLetter)
    {
        try
        {
            var query = $"SELECT MaxMediaAccessSpeed, WriteSpeed FROM Win32_CDROMDrive WHERE Drive = '{driveLetter}:'";
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            foreach (ManagementObject drive in results)
            {
                var maxReadSpeed = drive["MaxMediaAccessSpeed"];
                var writeSpeed = drive["WriteSpeed"];

                return new DriveSpeedInfo
                {
                    MaxReadSpeedKBps = maxReadSpeed != null ? Convert.ToUInt64(maxReadSpeed) : null,
                    MaxWriteSpeedKBps = writeSpeed != null ? Convert.ToUInt64(writeSpeed) : null
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get drive speed for {Letter}", driveLetter);
        }

        return null;
    }

    /// <summary>
    /// Get drive error rate (if available via SMART)
    /// Note: Optical drives rarely expose SMART data, but we'll try
    /// </summary>
    private uint? GetDriveErrorRate(string driveLetter)
    {
        // Optical drives typically don't expose error rates via WMI
        // This would require direct IOCTL calls to the drive
        // For now, return null
        return null;
    }

    /// <summary>
    /// Check if transfer mode indicates PIO mode
    /// </summary>
    private bool IsPioMode(string? transferMode)
    {
        if (string.IsNullOrEmpty(transferMode))
        {
            return false;
        }

        // PIO mode strings typically contain "PIO" or "PIO Mode"
        // DMA mode strings contain "DMA", "UDMA", "Ultra DMA"
        var mode = transferMode.ToUpperInvariant();

        if (mode.Contains("PIO") && !mode.Contains("DMA"))
        {
            return true;
        }

        // Also check for explicit PIO indicators
        if (mode.Contains("PROGRAMMED I/O") || mode.Contains("PROGRAMMED IO"))
        {
            return true;
        }

        return false;
    }
}

/// <summary>
/// Drive diagnostic information
/// </summary>
public sealed class DriveDiagnosticInfo
{
    public required string DriveLetter { get; init; }
    public bool IsHealthy { get; set; }
    public string? WarningMessage { get; set; }

    // Transfer mode info
    public string? TransferMode { get; set; }
    public string? TransferModeCurrent { get; set; }
    public bool IsUsingPioMode { get; set; }

    // IDE channel info
    public int? IdeChannelNumber { get; set; }
    public string? ControllerName { get; set; }

    // Speed capabilities
    public ulong? MaxReadSpeedKBps { get; set; }
    public ulong? MaxWriteSpeedKBps { get; set; }

    // Error tracking
    public uint? ErrorRate { get; set; }

    /// <summary>
    /// Get estimated rip speed in MB/s
    /// </summary>
    public double? GetEstimatedRipSpeedMBps()
    {
        if (IsUsingPioMode)
        {
            return 1.5; // PIO mode is typically 1-2 MB/s
        }

        if (MaxReadSpeedKBps.HasValue)
        {
            // Convert KB/s to MB/s and estimate actual throughput
            // DVD drives typically achieve 60-70% of max speed
            return (MaxReadSpeedKBps.Value / 1024.0) * 0.65;
        }

        // Default to 8x DVD speed (11 MB/s)
        return 11.0;
    }

    /// <summary>
    /// Get estimated time to rip a full DVD in minutes
    /// </summary>
    public double? GetEstimatedFullDiscRipMinutes()
    {
        var speedMBps = GetEstimatedRipSpeedMBps();
        if (!speedMBps.HasValue)
        {
            return null;
        }

        // Average DVD is ~7 GB
        const double avgDvdSizeGB = 7.0;
        const double mbPerGb = 1024.0;

        var totalMB = avgDvdSizeGB * mbPerGb;
        var timeSeconds = totalMB / speedMBps.Value;

        return timeSeconds / 60.0;
    }
}

/// <summary>
/// IDE channel information
/// </summary>
internal sealed class IdeChannelInfo
{
    public required string? ControllerName { get; init; }
    public int? ChannelNumber { get; init; }
    public required string TransferMode { get; init; }
    public required string CurrentTransferMode { get; init; }
}

/// <summary>
/// Drive speed information
/// </summary>
internal sealed class DriveSpeedInfo
{
    public ulong? MaxReadSpeedKBps { get; init; }
    public ulong? MaxWriteSpeedKBps { get; init; }
}
