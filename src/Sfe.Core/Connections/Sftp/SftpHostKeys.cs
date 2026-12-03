namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// The server's key, checked by its SHA-256 fingerprint as <c>ssh-keygen -l</c> and <c>ssh</c> show it
/// (<c>SHA256:</c> and unpadded base64): typed by the person at the sign-in once they checked it, kept with the
/// connection, compared at each connection before the name and password are sent.
/// </summary>
public static class SftpHostKeys
{
    /// <summary>What a fingerprint starts with.</summary>
    public const string Prefix = "SHA256:";

    /// <summary>
    /// A fingerprint as typed or copied (with or without <c>SHA256:</c>, a key type before it, padding after it), as
    /// kept; null when nothing is typed.
    /// </summary>
    public static string? Normalize(string? typed)
    {
        var text = typed?.Trim() ?? "";
        var start = text.IndexOf(Prefix, StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
            text = text[(start + Prefix.Length)..];
        // Copied from a sentence: what ends it goes too (base64 has no dot or comma).
        text = text.Trim().TrimEnd('=', '.', ',');
        return text.Length == 0 ? null : Prefix + text;
    }

    /// <summary>
    /// The server's fingerprint (unpadded base64, as SSH.NET gives it) is the one accepted.
    /// </summary>
    public static bool Matches(string? accepted, string fingerprint) =>
        accepted is not null && string.Equals(accepted, Prefix + fingerprint.TrimEnd('='), StringComparison.Ordinal);

    /// <summary>What the person reads when the key was not typed yet, or another was.</summary>
    public static string Unchecked(string? typed, string seen) =>
        typed is null
            ? $"Check the server's key before connecting: make sure {seen} is the server's own (ask whoever runs "
                + "it), then copy it into “Server's key” and continue."
            : $"The server shows the key {seen}, not the one typed: make sure it is the server's own before "
                + "connecting (ask whoever runs it).";

    /// <summary>The key changed since the connection was made.</summary>
    public const string Changed =
        "The server shows another key than when the connection was made: sign in again to check the new one.";
}
