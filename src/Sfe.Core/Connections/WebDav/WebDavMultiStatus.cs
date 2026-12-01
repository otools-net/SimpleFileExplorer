using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// Reads a <c>207 Multi-Status</c> answer one <c>response</c> at a time (a folder of many items is never held as one
/// document); an item outside the connection's address, or of a name no path can hold, is left out.
/// </summary>
internal static class WebDavMultiStatus
{
    private static readonly XNamespace Dav = "DAV:";
    private static readonly XNamespace OwnCloud = "http://owncloud.org/ns";
    private static readonly XNamespace Nextcloud = "http://nextcloud.org/ns";

    private static readonly XmlReaderSettings Settings = new()
    {
        Async = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true,
    };

    public static async Task<List<WebDavEntry>> ReadAsync(
        Stream answer,
        Uri address,
        CancellationToken cancellationToken
    )
    {
        var top = Decoded(address.AbsolutePath);
        List<WebDavEntry> entries = [];
        using var reader = XmlReader.Create(answer, Settings);
        await reader.MoveToContentAsync();
        while (!reader.EOF)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (
                reader.NodeType == XmlNodeType.Element
                && reader.LocalName == "response"
                && reader.NamespaceURI == "DAV:"
            )
            {
                var response = (XElement)await XNode.ReadFromAsync(reader, cancellationToken);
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
        XElement? Prop(XName name) => found.FirstOrDefault(p => p.Name == name);

        var isFolder = Prop(Dav + "resourcetype")?.Element(Dav + "collection") is not null;
        return new WebDavEntry(
            path,
            isFolder,
            isFolder ? null : Number(Prop(Dav + "getcontentlength")),
            Date(Prop(Dav + "getlastmodified")),
            Number(Prop(Dav + "quota-used-bytes")),
            Number(Prop(Dav + "quota-available-bytes")),
            Prop(OwnCloud + "fileid")?.Value.Trim() is { Length: > 0 } id ? id : null,
            Prop(OwnCloud + "permissions")?.Value.Trim(),
            Prop(Nextcloud + "has-preview")?.Value.Trim() switch
            {
                "true" or "1" => true,
                "false" or "0" => false,
                _ => null,
            }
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
