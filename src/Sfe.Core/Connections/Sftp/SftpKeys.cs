using System.Text;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// A private key pasted into the sign-in form: a one-line field loses the key's line breaks (browsers drop them or
/// make them spaces), so its lines are made again from its armour (<c>-----BEGIN … KEY-----</c>), body and, for an
/// old encrypted PEM key, its two header lines.
/// </summary>
public static partial class SftpKeys
{
    private const int LineLength = 64;

    /// <summary>The key's text with its lines; null when it holds no key's armour.</summary>
    public static string? Normalize(string? pasted)
    {
        var text = pasted?.Replace("\r\n", "\n", StringComparison.Ordinal).Trim() ?? "";
        if (Armour().Match(text) is not { Success: true } key)
            return null;
        if (text.Contains('\n', StringComparison.Ordinal))
            return text + "\n";

        var words = key.Groups["body"].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var headers = words.Length > 4 && words[0] == "Proc-Type:" ? 4 : 0;
        var lines = new StringBuilder($"-----BEGIN {key.Groups["kind"].Value}-----\n");
        if (headers > 0)
            lines.Append($"{words[0]} {words[1]}\n{words[2]} {words[3]}\n\n");
        var body = string.Concat(words.Skip(headers));
        for (var start = 0; start < body.Length; start += LineLength)
            lines.Append(body.AsSpan(start, Math.Min(LineLength, body.Length - start))).Append('\n');
        return lines.Append($"-----END {key.Groups["kind"].Value}-----\n").ToString();
    }

    [GeneratedRegex(@"^-----BEGIN (?<kind>[A-Z0-9 ]+)-----(?<body>.*)-----END \k<kind>-----$", RegexOptions.Singleline)]
    private static partial Regex Armour();
}
