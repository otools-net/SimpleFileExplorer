using Microsoft.AspNetCore.Http.Features;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// What a WebDAV address names (agents/docs/features/webdav-server.md, §3): the server's root (<c>/dav/</c>), or a
/// space by its slug and a path in it. Read from the address as the client sent it and decoded once, segment by
/// segment, so that an encoded <c>/</c>, <c>\</c>, NUL, <c>.</c> or <c>..</c> never becomes a separator or a way up.
/// </summary>
/// <param name="Slug">The space's slug; null for the server's root.</param>
/// <param name="Segments">The names below the space, decoded; empty for the space's top.</param>
public sealed record DavTarget(string? Slug, IReadOnlyList<string> Segments)
{
    /// <summary>The path below the space as the library names it (<c>a/b.jpg</c>); empty for its top.</summary>
    public string Relative => string.Join('/', Segments);

    /// <summary>
    /// The target of the request; null when its address holds a segment that is empty, encodes a separator or NUL,
    /// or climbs (<c>.</c>, <c>..</c>).
    /// </summary>
    public static DavTarget? Of(HttpContext context)
    {
        var raw = RawPath(context);
        var skipped = context.Request.PathBase.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
        var parts = raw.Split('/');
        // parts[0] is the empty text before the first "/", then the virtual directory's segments, then "dav".
        var first = 1 + skipped;
        if (parts.Length <= first || !parts[first].Equals("dav", StringComparison.OrdinalIgnoreCase))
            return null;
        return Named(parts[(first + 1)..]);
    }

    /// <summary>
    /// The target named by <paramref name="below"/>, the raw path after <c>/dav/</c> (<c>slug/a%20b/c</c>); null when
    /// a segment is refused.
    /// </summary>
    public static DavTarget? Below(string below) => Named(below.Split('/'));

    private static DavTarget? Named(string[] rest)
    {
        if (rest.Length > 0 && rest[^1].Length == 0)
            rest = rest[..^1];
        List<string> names = [];
        foreach (var part in rest)
        {
            if (Decoded(part) is not { } name)
                return null;
            names.Add(name);
        }
        return names.Count == 0 ? new DavTarget(null, []) : new DavTarget(names[0], names[1..]);
    }

    /// <summary>One segment decoded; null when it is empty or names no single file or folder.</summary>
    private static string? Decoded(string part)
    {
        if (part.Length == 0)
            return null;
        string name;
        try
        {
            name = Uri.UnescapeDataString(part);
        }
        catch (UriFormatException)
        {
            return null;
        }
        var refused = name is "." or ".." || name.Contains('/') || name.Contains('\\') || name.Contains('\0');
        return refused ? null : name;
    }

    /// <summary>
    /// The path as the client wrote it (the request line's target without its query); the decoded path written
    /// again when the server gives none.
    /// </summary>
    private static string RawPath(HttpContext context)
    {
        var target = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
        if (target is { Length: > 0 } && target[0] == '/')
        {
            var query = target.IndexOf('?', StringComparison.Ordinal);
            return query < 0 ? target : target[..query];
        }
        return context.Request.PathBase.Add(context.Request.Path).ToUriComponent();
    }
}
