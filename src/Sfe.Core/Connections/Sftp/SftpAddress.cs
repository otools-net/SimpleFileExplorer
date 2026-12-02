namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// Where an SFTP connection goes, as typed: <c>host</c>, <c>host:port</c>, <c>[::1]:2222</c> or
/// <c>sftp://host:port/folder</c>. No name or password in it, no query.
/// </summary>
/// <param name="Host">The server's name or address.</param>
/// <param name="Port">Its port: the one typed, or the usual one.</param>
/// <param name="Folder">The server's folder typed after the host (absolute, decoded); null for the account's home.
/// </param>
public sealed record SftpAddress(string Host, int Port, string? Folder)
{
    /// <summary>The usual port of SSH.</summary>
    public const int DefaultPort = 22;

    /// <summary>What was typed, read; null when it isn't an SFTP server's address.</summary>
    public static SftpAddress? Parse(string? typed)
    {
        var text = typed?.Trim() ?? "";
        if (text.Length == 0 || text.Any(char.IsWhiteSpace))
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "sftp://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var address) || address.Scheme != "sftp")
            return null;
        var rest = address.UserInfo.Length + address.Query.Length + address.Fragment.Length;
        if (rest > 0 || address.IdnHost.Length == 0)
            return null;
        var folder = Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/');
        return new SftpAddress(
            address.IdnHost,
            address.Port > 0 ? address.Port : DefaultPort,
            folder.Length == 0 ? null : folder
        );
    }

    /// <summary>The host, with its port when not the usual one (to show).</summary>
    public string Shown => Port == DefaultPort ? Host : $"{Host}:{Port}";
}
