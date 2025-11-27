using System.Text;

namespace Runner.Service.Process;

/// <summary>
/// Builds safe command-line arguments for CreateProcess
/// </summary>
public static class ArgBuilder
{
    /// <summary>
    /// Converts an array of arguments into a properly escaped command line string
    /// </summary>
    public static string BuildCommandLine(string exe, string[] args)
    {
        if (args.Length == 0)
            return QuoteIfNeeded(exe);

        var sb = new StringBuilder();
        sb.Append(QuoteIfNeeded(exe));

        foreach (var arg in args)
        {
            sb.Append(' ');
            sb.Append(QuoteIfNeeded(arg));
        }

        return sb.ToString();
    }

    private static string QuoteIfNeeded(string arg)
    {
        if (string.IsNullOrEmpty(arg))
            return "\"\"";

        // Check if quoting is needed
        bool needsQuote = false;
        foreach (var c in arg)
        {
            if (c == ' ' || c == '\t' || c == '\n' || c == '\v' || c == '"')
            {
                needsQuote = true;
                break;
            }
        }

        if (!needsQuote)
            return arg;

        // Build quoted and escaped string
        var sb = new StringBuilder();
        sb.Append('"');

        int backslashCount = 0;
        foreach (var c in arg)
        {
            if (c == '\\')
            {
                backslashCount++;
            }
            else if (c == '"')
            {
                // Escape all backslashes before the quote, plus the quote itself
                sb.Append('\\', backslashCount * 2 + 1);
                sb.Append('"');
                backslashCount = 0;
            }
            else
            {
                // Regular character, flush backslashes
                if (backslashCount > 0)
                {
                    sb.Append('\\', backslashCount);
                    backslashCount = 0;
                }
                sb.Append(c);
            }
        }

        // Handle trailing backslashes
        if (backslashCount > 0)
        {
            sb.Append('\\', backslashCount * 2);
        }

        sb.Append('"');
        return sb.ToString();
    }
}
