using System.Text;

namespace Runner.Service.Process;

/// <summary>
/// UTF-8 encoding normalization for process output
/// </summary>
public static class EncodingHelper
{
    private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>
    /// Normalizes bytes to UTF-8, stripping BOM if present
    /// </summary>
    public static string NormalizeToUtf8String(byte[] bytes)
    {
        if (bytes.Length == 0)
            return string.Empty;

        // Strip UTF-8 BOM if present
        int offset = 0;
        if (bytes.Length >= 3 &&
            bytes[0] == Utf8Bom[0] &&
            bytes[1] == Utf8Bom[1] &&
            bytes[2] == Utf8Bom[2])
        {
            offset = 3;
        }

        return Utf8NoBom.GetString(bytes, offset, bytes.Length - offset);
    }

    /// <summary>
    /// Converts string to UTF-8 bytes without BOM
    /// </summary>
    public static byte[] ToUtf8Bytes(string text)
    {
        return Utf8NoBom.GetBytes(text);
    }

    /// <summary>
    /// Strips ANSI/VT escape sequences for plain text storage
    /// </summary>
    public static string StripVtSequences(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        var sb = new StringBuilder(input.Length);
        int i = 0;

        while (i < input.Length)
        {
            if (input[i] == '\x1b' && i + 1 < input.Length && input[i + 1] == '[')
            {
                // Skip CSI sequence
                i += 2;
                while (i < input.Length)
                {
                    char c = input[i++];
                    if ((c >= '@' && c <= '~') || c == 'm')
                        break;
                }
            }
            else if (input[i] == '\x1b' && i + 1 < input.Length && input[i + 1] == ']')
            {
                // Skip OSC sequence
                i += 2;
                while (i < input.Length)
                {
                    if (input[i++] == '\x07')
                        break;
                }
            }
            else
            {
                sb.Append(input[i++]);
            }
        }

        return sb.ToString();
    }
}
