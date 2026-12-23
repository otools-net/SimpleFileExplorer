using System.Security;
using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A LOCK's body, <c>lockinfo</c> (RFC 4918, §14.11): its scope (exclusive or shared), its type (write, the only
/// one) and what the client says of itself (<c>owner</c>). Read whole up to <see cref="MaxBytes"/>, with
/// <see cref="DavBodies"/>' rules (no DTD, no entity, 16 levels at most).
/// </summary>
/// <param name="Exclusive">An exclusive lock; else shared.</param>
/// <param name="Owner">The owner's XML, at most <see cref="MaxOwner"/> characters (else its text, cut); or
/// null.</param>
public sealed record DavLockInfo(bool Exclusive, string? Owner)
{
    /// <summary>The largest LOCK body read.</summary>
    public const int MaxBytes = 16 * 1024;

    /// <summary>The most characters of the owner kept.</summary>
    public const int MaxOwner = 1024;

    /// <summary>
    /// The lock <paramref name="body"/> asks for; null when it isn't a <c>lockinfo</c> of a write lock.
    /// </summary>
    public static DavLockInfo? Parse(byte[] body)
    {
        try
        {
            return IsShallow(body) ? Read(body) : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>No element of the body is deeper than <see cref="DavBodies.MaxDepth"/>.</summary>
    private static bool IsShallow(byte[] body)
    {
        using var reader = XmlReader.Create(new MemoryStream(body), DavBodies.ReaderSettings);
        while (reader.Read())
        {
            if (reader.Depth > DavBodies.MaxDepth)
                return false;
        }
        return true;
    }

    private static DavLockInfo? Read(byte[] body)
    {
        using var reader = XmlReader.Create(new MemoryStream(body), DavBodies.ReaderSettings);
        if (reader.MoveToContent() != XmlNodeType.Element || !IsDav(reader, "lockinfo"))
            return null;
        bool? exclusive = null;
        var write = false;
        string? owner = null;
        reader.Read();
        while (!reader.EOF && reader.Depth >= 1)
        {
            if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1)
            {
                reader.Read();
                continue;
            }
            if (IsDav(reader, "owner"))
            {
                owner = OwnerOf(reader);
                continue;
            }
            var (local, inner) = (reader.LocalName, ChildOf(reader));
            if (local == "lockscope")
            {
                exclusive = inner switch
                {
                    "exclusive" => true,
                    "shared" => false,
                    _ => exclusive,
                };
            }
            else if (local == "locktype")
            {
                write |= inner == "write";
            }
        }
        return exclusive is { } scope && write ? new DavLockInfo(scope, owner) : null;
    }

    /// <summary>The local name of the element's first child of WebDAV's namespace; the reader moved past it.</summary>
    private static string? ChildOf(XmlReader reader)
    {
        var depth = reader.Depth;
        string? child = null;
        while (reader.Read() && reader.Depth > depth)
        {
            if (child is null && reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == DavName.Dav)
                child = reader.LocalName;
        }
        return child;
    }

    /// <summary>The owner as XML when short enough, else its text cut; the reader moved past it.</summary>
    private static string? OwnerOf(XmlReader reader)
    {
        var xml = reader.ReadInnerXml().Trim();
        if (xml.Length == 0)
            return null;
        if (xml.Length <= MaxOwner)
            return xml;
        var text = TextOf(xml);
        return SecurityElement.Escape(text.Length <= MaxOwner ? text : text[..MaxOwner]);
    }

    private static string TextOf(string xml)
    {
        var settings = DavBodies.ReaderSettings.Clone();
        settings.ConformanceLevel = ConformanceLevel.Fragment;
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        var text = new System.Text.StringBuilder();
        while (reader.Read() && text.Length <= MaxOwner)
        {
            if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
                text.Append(reader.Value);
        }
        return text.ToString().Trim();
    }

    private static bool IsDav(XmlReader reader, string local) =>
        reader.LocalName == local && reader.NamespaceURI == DavName.Dav;
}
