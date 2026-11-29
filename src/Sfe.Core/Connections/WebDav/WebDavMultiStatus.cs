using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>One item of a <c>PROPFIND</c>'s answer, with the properties the server gave (status 200).</summary>
/// <param name="Path">Decoded, from the connection's address (not its root folder), without <c>/</c> at either
/// end.</param>
internal sealed record WebDavEntry(
    string Path,
    bool IsFolder,
    long? Length,
    DateTime? Modified,
    long? QuotaUsed = null,
    long? QuotaAvailable = null
);

/// <summary>
/// Reads a <c>207 Multi-Status</c> answer one <c>response</c> at a time (a folder of many items is never held as one
/// document); an item outside the connection's address, or of a name no path can hold, is left out.
/// </summary>
internal static class WebDavMultiStatus
{
    private static readonly XNamespace Dav = "DAV:";

    private static readonly XmlReaderSettings Settings = new()
    {
        Async = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true,
    };

    public static async Task<List<WebDavEntry>> ReadAsync(Stream answer, Uri address, CancellationToken token)
    {
        var top = Decoded(address.AbsolutePath);
        List<WebDavEntry> entries = [];
        using var reader = XmlReader.Create(answer, Settings);
        await reader.MoveToContentAsync();
        while (!reader.EOF)
        {
            token.ThrowIfCancellationRequested();
            if (
                reader.NodeType == XmlNodeType.Element
                && reader.LocalName == "response"
                && reader.NamespaceURI == "DAV:"
            )
            {
                var response = (XElement)await XNode.ReadFromAsync(reader, token);
                if (EntryOf(response, address, top) is { } entry)
                    entries.Add(entry);
            }
            else if (!await reader.ReadAsync())
            {
                break;
            }
        }
        return entries;
    }

    private static WebDavEntry? EntryOf(XElement response, Uri address, string top)
    {
        if (response.Element(Dav + "href")?.Value.Trim() is not { Length: > 0 } href)
            return null;
        if (!Uri.TryCreate(address, href, out var at))
            return null;
        var full = Decoded(at.AbsolutePath);
        if (!full.StartsWith(top, StringComparison.Ordinal) || (full.Length > top.Length && full[top.Length] != '/'))
            return null;
        var path = full[top.Length..].Trim('/');
        if (path.Length > 0 && path.Split('/').Any(name => name.Length == 0 || name is "." or ".."))
            return null;
        return EntryAt(path, response);
    }

    private static WebDavEntry EntryAt(string path, XElement response)
    {
        var found = response
            .Elements(Dav + "propstat")
            .Where(p => p.Element(Dav + "status")?.Value.Contains(" 200 ", StringComparison.Ordinal) ?? false)
            .SelectMany(p => p.Elements(Dav + "prop").Elements())
            .ToList();
        XElement? Prop(string name) => found.FirstOrDefault(p => p.Name == Dav + name);

        var isFolder = Prop("resourcetype")?.Element(Dav + "collection") is not null;
        return new WebDavEntry(
            path,
            isFolder,
            isFolder ? null : Number(Prop("getcontentlength")),
            Date(Prop("getlastmodified")),
            Number(Prop("quota-used-bytes")),
            Number(Prop("quota-available-bytes"))
        );
    }

    /// <summary>The path's letters, without the <c>/</c> at its end.</summary>
    private static string Decoded(string path) => Uri.UnescapeDataString(path).TrimEnd('/');

    private static long? Number(XElement? prop) =>
        long.TryParse(prop?.Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    private static DateTime? Date(XElement? prop) =>
        DateTimeOffset.TryParse(
            prop?.Value.Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var date
        )
            ? date.UtcDateTime
            : null;
}
