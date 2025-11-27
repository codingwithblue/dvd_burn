using System.IO;
using Microsoft.Extensions.Logging;

namespace Runner.Service.MakeMkv;

/// <summary>
/// Detects duplicate MKV rips and suggests next available index (_2, _3, etc.)
/// </summary>
public sealed class DuplicateDetector
{
    private readonly ILogger<DuplicateDetector> _logger;

    public DuplicateDetector(ILogger<DuplicateDetector> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Check if MKV files already exist for this disc label in destination folder
    /// Returns next available index (_2, _3, etc.)
    /// </summary>
    public DuplicateCheckResult CheckForDuplicates(string baseRipFolder, string discLabel)
    {
        try
        {
            // Sanitize disc label for filesystem
            var sanitizedLabel = SanitizeLabel(discLabel);

            // Example: baseRipFolder = "C:\Videos", discLabel = "INCEPTION"
            // Check for: C:\Videos\INCEPTION\*.mkv AND C:\Videos\INCEPTION*.mkv
            var basePath = Path.Combine(baseRipFolder, sanitizedLabel);

            _logger.LogDebug("Checking for duplicates: {BasePath}", basePath);

            // Check subfolder for MKV files
            var mkvFiles = Directory.Exists(basePath)
                ? Directory.GetFiles(basePath, "*.mkv", SearchOption.AllDirectories)
                : Array.Empty<string>();

            // ALSO check base folder for files matching disc label pattern (e.g., "Across The Universe-*.mkv")
            var basefolderPattern = $"{sanitizedLabel}*.mkv";
            var baseFolderMkvs = Directory.Exists(baseRipFolder)
                ? Directory.GetFiles(baseRipFolder, basefolderPattern, SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();

            var totalMkvCount = mkvFiles.Length + baseFolderMkvs.Length;

            if (totalMkvCount == 0)
            {
                // No duplicate, first rip
                _logger.LogInformation("No duplicate found for {Label}, using {Path}", discLabel, basePath);

                return new DuplicateCheckResult
                {
                    IsDuplicate = false,
                    DestinationPath = basePath,
                    NextIndex = 1,
                    ExistingMkvCount = 0
                };
            }

            // Found duplicate, find next available index
            _logger.LogInformation(
                "Duplicate found for {Label} (existing: {Count} files in subfolder, {BaseCount} in base folder)",
                discLabel, mkvFiles.Length, baseFolderMkvs.Length);

            int nextIndex = 2;
            string nextPath;

            while (nextIndex < 100) // Safety limit
            {
                nextPath = Path.Combine(baseRipFolder, $"{sanitizedLabel}_{nextIndex}");

                // Check both subfolder AND base folder for _2, _3, etc. patterns
                var nextMkvFiles = Directory.Exists(nextPath)
                    ? Directory.GetFiles(nextPath, "*.mkv", SearchOption.AllDirectories)
                    : Array.Empty<string>();

                var nextBasePattern = $"{sanitizedLabel}_{nextIndex}*.mkv";
                var nextBaseFolderMkvs = Directory.Exists(baseRipFolder)
                    ? Directory.GetFiles(baseRipFolder, nextBasePattern, SearchOption.TopDirectoryOnly)
                    : Array.Empty<string>();

                if (nextMkvFiles.Length == 0 && nextBaseFolderMkvs.Length == 0)
                {
                    _logger.LogInformation(
                        "Suggesting _{Index}: {NextPath}",
                        nextIndex, nextPath);

                    return new DuplicateCheckResult
                    {
                        IsDuplicate = true,
                        DestinationPath = nextPath,
                        NextIndex = nextIndex,
                        ExistingMkvCount = totalMkvCount,
                        ExistingPath = mkvFiles.Length > 0 ? basePath : baseRipFolder
                    };
                }

                nextIndex++;
            }

            // Fallback if we hit limit
            _logger.LogWarning("Hit index limit (100) for {Label}, using timestamped folder", discLabel);
            var timestampPath = Path.Combine(baseRipFolder, $"{sanitizedLabel}_{DateTime.Now:yyyyMMdd_HHmmss}");

            return new DuplicateCheckResult
            {
                IsDuplicate = true,
                DestinationPath = timestampPath,
                NextIndex = nextIndex,
                ExistingMkvCount = totalMkvCount,
                ExistingPath = mkvFiles.Length > 0 ? basePath : baseRipFolder
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking for duplicates: {Label}", discLabel);

            // Return safe default (first rip)
            return new DuplicateCheckResult
            {
                IsDuplicate = false,
                DestinationPath = Path.Combine(baseRipFolder, SanitizeLabel(discLabel)),
                NextIndex = 1,
                ExistingMkvCount = 0
            };
        }
    }

    /// <summary>
    /// Sanitize disc label for safe filesystem usage
    /// Removes invalid characters and limits length
    /// </summary>
    private static string SanitizeLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            return "UNTITLED";

        // Remove invalid path characters
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new string(label
            .Where(c => !invalidChars.Contains(c))
            .ToArray());

        // Trim and limit length
        sanitized = sanitized.Trim();
        if (sanitized.Length > 100)
            sanitized = sanitized.Substring(0, 100);

        return string.IsNullOrWhiteSpace(sanitized) ? "UNTITLED" : sanitized;
    }
}

/// <summary>
/// Result of duplicate check operation
/// </summary>
public sealed class DuplicateCheckResult
{
    /// <summary>
    /// True if MKV files already exist for this disc label
    /// </summary>
    public bool IsDuplicate { get; set; }

    /// <summary>
    /// Suggested destination path for this rip
    /// If not duplicate: baseFolder\Label
    /// If duplicate: baseFolder\Label_2 (or next available)
    /// </summary>
    public string DestinationPath { get; set; } = string.Empty;

    /// <summary>
    /// Next available index (1 for first rip, 2+ for duplicates)
    /// </summary>
    public int NextIndex { get; set; }

    /// <summary>
    /// Number of MKV files found in existing path
    /// </summary>
    public int ExistingMkvCount { get; set; }

    /// <summary>
    /// Path to existing rip (if duplicate)
    /// </summary>
    public string? ExistingPath { get; set; }
}
