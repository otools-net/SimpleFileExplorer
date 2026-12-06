using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A PROPPATCH's body (RFC 4918, §14.19 <c>propertyupdate</c>): read with <see cref="DavBodies"/>' guards (no DTD,
/// no entity, 16 levels), at most <see cref="MaxProperties"/> properties.
/// </summary>
public static class DavPatchBodies
{
    /// <summary>The most properties a PROPPATCH may set or remove.</summary>
    public const int MaxProperties = 50;

    /// <summary>The properties of a <c>propertyupdate</c>, in order; null when the body isn't one (400).</summary>
    public static IReadOnlyList<DavPatch>? Parse(byte[] body)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(body), DavBodies.ReaderSettings);
            if (reader.MoveToContent() != XmlNodeType.Element || !IsDav(reader, "propertyupdate"))
                return null;
            return Patches(reader);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static List<DavPatch>? Patches(XmlReader reader)
    {
        List<DavPatch> patches = [];
        var removing = false;
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.Depth > DavBodies.MaxDepth || patches.Count > MaxProperties)
                return null;
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
                continue;
            }
            if (reader.Depth == 1)
                removing = IsDav(reader, "remove");
            if (reader.Depth != 3)
            {
                reader.Read();
                continue;
            }
            var name = new DavName(reader.NamespaceURI, reader.LocalName);
            var value = "";
            if (reader.IsEmptyElement)
                reader.Read();
            else
                value = reader.ReadInnerXml();
            patches.Add(new DavPatch(name, removing ? null : value.Trim()));
        }
        return patches.Count is > 0 and <= MaxProperties ? patches : null;
    }

    private static bool IsDav(XmlReader reader, string local) =>
        reader.LocalName == local && reader.NamespaceURI == DavName.Dav;
}
