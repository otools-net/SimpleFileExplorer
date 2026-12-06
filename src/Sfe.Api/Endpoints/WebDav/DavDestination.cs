namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// Where a MOVE or COPY goes: its <c>Destination</c> header (RFC 4918, §10.3), an address on this server, in the same
/// space (agents/docs/features/webdav-server-security.md, "Destination pointing elsewhere"). The host and port must be
/// the request's (the scheme is not compared: a proxy ends TLS), the path under the drive's own base, and each segment
/// is decoded once and checked as the request's own address is (<see cref="DavTarget"/>).
/// </summary>
internal static class DavDestination
{
    private const int MaxLength = 8 * 1024;

    /// <summary>
    /// The names below the space's top that <c>Destination</c> names; else the status to answer: 400 (missing or not
    /// an address), 502 (another server, outside the drive, or another space).
    /// </summary>
    public static (IReadOnlyList<string>? Segments, int Refusal) Of(HttpContext context, string slug) =>
        Resolve(context, context.Request.Headers["Destination"].ToString().Trim(), slug);

    /// <summary>
    /// The names below the space's top that <paramref name="header"/> names, an address of this server as a
    /// <c>Destination</c> or an <c>If</c> header's tag writes it; else the status to answer (as <see cref="Of"/>).
    /// </summary>
    public static (IReadOnlyList<string>? Segments, int Refusal) Resolve(
        HttpContext context,
        string header,
        string slug
    )
    {
        if (header.Length is 0 or > MaxLength)
            return (null, StatusCodes.Status400BadRequest);
        var path = PathOf(context, header, out var sameHost);
        if (path is null)
            return (null, StatusCodes.Status400BadRequest);
        if (!sameHost)
            return (null, StatusCodes.Status502BadGateway);
        var root = DavHrefs.Of(context).Root;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return (null, StatusCodes.Status502BadGateway);
        if (DavTarget.Below(path[root.Length..]) is not { } target)
            return (null, StatusCodes.Status400BadRequest);
        if (target.Slug is not { } named || !named.Equals(slug, StringComparison.OrdinalIgnoreCase))
            return (null, StatusCodes.Status502BadGateway);
        return (target.Segments, 0);
    }

    /// <summary>
    /// The path of <paramref name="header"/> as written (its query and fragment cut); whether it names this host and
    /// port. Null when it is neither an absolute address nor a path.
    /// </summary>
    private static string? PathOf(HttpContext context, string header, out bool sameHost)
    {
        sameHost = true;
        string path;
        if (header.StartsWith('/'))
        {
            path = header;
        }
        else
        {
            var scheme = header.IndexOf("://", StringComparison.Ordinal);
            if (scheme <= 0)
                return null;
            var slash = header.IndexOf('/', scheme + 3);
            var authority = slash < 0 ? header[(scheme + 3)..] : header[(scheme + 3)..slash];
            path = slash < 0 ? "/" : header[slash..];
            sameHost = SameHost(context, header[..scheme], authority);
        }
        var end = path.IndexOfAny(['?', '#']);
        return end < 0 ? path : path[..end];
    }

    /// <summary>The authority names the request's host and port (a missing port: the scheme's own).</summary>
    private static bool SameHost(HttpContext context, string scheme, string authority)
    {
        if (!Uri.TryCreate($"{scheme}://{authority}/", UriKind.Absolute, out var named))
            return false;
        var host = context.Request.Host;
        var port = host.Port ?? (context.Request.IsHttps ? 443 : 80);
        // "[::1]" names no port; "[::1]:8080" and "host:8080" do.
        var namesPort = authority.LastIndexOf(':') > authority.LastIndexOf(']');
        var namedPort = namesPort ? named.Port : port;
        var hostName = host.Host.Trim('[', ']');
        return string.Equals(named.Host.Trim('[', ']'), hostName, StringComparison.OrdinalIgnoreCase)
            && namedPort == port;
    }
}
