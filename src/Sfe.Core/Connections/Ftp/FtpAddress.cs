namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// Where an FTP connection goes, as typed: <c>host</c>, <c>host:port</c>, <c>[::1]:2121</c>,
/// <c>ftp://host:port/folder</c> (TLS asked for on the usual port, 21) or <c>ftps://host/folder</c> (TLS from the
/// first byte, port 990). No name or password in it, no query.
/// </summary>
/// <param name="Host">The server's name or address.</param>
/// <param name="Port">Its port: the one typed, or the usual one.</param>
/// <param name="Folder">The server's folder typed after the host (absolute, decoded); null for the account's home.
/// </param>
/// <param name="Implicit">Typed <c>ftps://</c>: TLS from the first byte (implicit FTPS) instead of asked for.</param>
public sealed record FtpAddress(string Host, int Port, string? Folder, bool Implicit = false)
{
    /// <summary>The usual port of FTP, and of TLS asked for.</summary>
    public const int DefaultPort = 21;

    /// <summary>The usual port of implicit FTPS.</summary>
    public const int ImplicitPort = 990;

    /// <summary>What was typed, read; null when it isn't an FTP server's address.</summary>
    public static FtpAddress? Parse(string? typed)
    {
        var text = typed?.Trim() ?? "";
        // .NET reads an ftp:// address's ? and # as part of its path: refused as a query.
        if (text.Length == 0 || text.Any(c => char.IsWhiteSpace(c) || c is '?' or '#'))
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "ftp://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var address) || address.Scheme is not ("ftp" or "ftps"))
            return null;
        var rest = address.UserInfo.Length + address.Query.Length + address.Fragment.Length;
        if (rest > 0 || address.IdnHost.Length == 0)
            return null;
        var isImplicit = address.Scheme == "ftps";
        var folder = Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/');
        // Uri gives ftp its port 21 when none is typed; ftps has none of its own.
        var port = address.IsDefaultPort || address.Port <= 0 ? UsualPort(isImplicit) : address.Port;
        return new FtpAddress(address.IdnHost, port, folder.Length == 0 ? null : folder, isImplicit);
    }

    /// <summary>The host, with its port when not the usual one (to show).</summary>
    public string Shown => Port == UsualPort(Implicit) ? Host : $"{Host}:{Port}";

    private static int UsualPort(bool isImplicit) => isImplicit ? ImplicitPort : DefaultPort;
}
