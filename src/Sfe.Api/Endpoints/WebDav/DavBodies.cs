using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// WebDAV request bodies (agents/docs/features/webdav-server-security.md, "XML attacks"): read whole up to a size
/// before anything parses them, then parsed with no DTD, no entity and no resolver, at most 16 levels deep and 100
/// property names.
/// </summary>
public static class DavBodies
{
    /// <summary>The largest PROPFIND body read.</summary>
    public const int MaxPropfindBytes = 64 * 1024;

    /// <summary>The most property names a PROPFIND may ask for.</summary>
    public const int MaxNames = 100;

    /// <summary>The deepest element a body may hold.</summary>
    public const int MaxDepth = 16;

    /// <summary>How every body is read: no DTD, no entity, no resolver.</summary>
    internal static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersFromEntities = 0,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        IgnoreWhitespace = true,
    };

    /// <summary>
    /// The body of <paramref name="request"/> up to <paramref name="limit"/> bytes; null when it is longer (413).
    /// </summary>
    public static async Task<byte[]?> ReadAsync(HttpRequest request, int limit, CancellationToken cancellationToken)
    {
        if (request.ContentLength > limit)
            return null;
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit)
                return null;
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    /// <summary>The question of a PROPFIND body; null when it isn't one (400).</summary>
    public static DavPropfind? Propfind(byte[] body)
    {
        if (body.Length == 0)
            return DavPropfind.All;
        try
        {
            return ParsePropfind(body);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static DavPropfind? ParsePropfind(byte[] body)
    {
        using var reader = XmlReader.Create(new MemoryStream(body), ReaderSettings);
        if (reader.MoveToContent() != XmlNodeType.Element || !IsDav(reader, "propfind"))
            return null;
        DavPropfindMode? mode = null;
        var holdsNames = false;
        List<DavName> names = [];
        while (reader.Read())
        {
            if (reader.Depth > MaxDepth || names.Count > MaxNames)
                return null;
            if (reader.NodeType != XmlNodeType.Element)
                continue;
            if (reader.Depth == 1)
            {
                mode = ModeOf(reader) ?? mode;
                // prop and include (with allprop) hold the names asked for.
                holdsNames = IsDav(reader, "prop") || IsDav(reader, "include");
            }
            else if (reader.Depth == 2 && holdsNames)
            {
                names.Add(new DavName(reader.NamespaceURI, reader.LocalName));
            }
        }
        return mode is { } found && names.Count <= MaxNames ? new DavPropfind(found, names) : null;
    }

    /// <summary>The kind of answer an element of <c>propfind</c> asks for; null when it asks for none.</summary>
    private static DavPropfindMode? ModeOf(XmlReader reader) =>
        IsDav(reader, "allprop") ? DavPropfindMode.AllProp
        : IsDav(reader, "propname") ? DavPropfindMode.PropName
        : IsDav(reader, "prop") ? DavPropfindMode.Prop
        : null;

    private static bool IsDav(XmlReader reader, string local) =>
        reader.LocalName == local && reader.NamespaceURI == DavName.Dav;
}
