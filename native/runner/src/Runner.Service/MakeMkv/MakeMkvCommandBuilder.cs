using System.Text;

namespace Runner.Service.MakeMkv;

/// <summary>
/// Build safe MakeMKV command-line arguments
/// </summary>
public static class MakeMkvCommandBuilder
{
    /// <summary>
    /// Build makemkvcon arguments for ripping
    /// </summary>
    /// <param name="drive">Drive letter (e.g., "D")</param>
    /// <param name="dest">Destination folder</param>
    /// <param name="minLengthSeconds">Minimum title length in seconds (default 1200 = 20 min)</param>
    /// <returns>Array of arguments</returns>
    public static string[] BuildRipArgs(string drive, string dest, int minLengthSeconds = 1200)
    {
        if (string.IsNullOrEmpty(drive))
        {
            throw new ArgumentException("Drive letter is required", nameof(drive));
        }

        if (string.IsNullOrEmpty(dest))
        {
            throw new ArgumentException("Destination path is required", nameof(dest));
        }

        // Normalize drive letter
        var driveLetter = drive.Trim().ToUpper();
        if (driveLetter.Length > 1)
        {
            driveLetter = driveLetter.Substring(0, 1);
        }

        // Normalize destination path
        dest = Path.GetFullPath(dest);

        // Build source spec: prefer "dev:D:" over "disc:0"
        var source = $"dev:{driveLetter}:";

        // Build args
        var args = new List<string>
        {
            "-r",                           // Robot mode
            "--progress=-same",             // Progress to same stream (stdout)
            "mkv",                          // Action: extract to MKV
            source,                         // Source (dev:D: or disc:0)
            "all",                          // All titles
            dest,                           // Destination folder
            $"--minlength={minLengthSeconds}"  // Minimum title length
        };

        return args.ToArray();
    }

    /// <summary>
    /// Quote an argument if it contains spaces
    /// </summary>
    public static string QuoteArgument(string arg)
    {
        if (string.IsNullOrEmpty(arg))
        {
            return "\"\"";
        }

        if (!arg.Contains(' ') && !arg.Contains('"'))
        {
            return arg;
        }

        // Escape quotes and wrap in quotes
        return "\"" + arg.Replace("\"", "\\\"") + "\"";
    }

    /// <summary>
    /// Join arguments into command line string (for display only)
    /// </summary>
    public static string FormatCommandLine(string exe, string[] args)
    {
        var sb = new StringBuilder();
        sb.Append(QuoteArgument(exe));

        foreach (var arg in args)
        {
            sb.Append(' ');
            sb.Append(QuoteArgument(arg));
        }

        return sb.ToString();
    }
}
