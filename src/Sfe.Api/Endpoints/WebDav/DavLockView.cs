using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The locks of a space as a PROPFIND shows them (<c>lockdiscovery</c>): those of each item, its own and those of
/// everything below a folder above it, each with the href of the item it was taken on.
/// </summary>
public sealed class DavLockView(DavLocks locks, int space, DavHrefs hrefs, string slug)
{
    /// <summary>Writes the <c>activelock</c>s of <paramref name="entry"/>.</summary>
    public void Write(XmlWriter writer, DavEntry entry)
    {
        if (entry.Path is not { } path)
            return;
        var now = locks.Now;
        foreach (var held in locks.Covering(space, path))
            DavLockXml.WriteActive(writer, held, RootOf(held, entry, path), now);
    }

    /// <summary>
    /// The href of the item <paramref name="held"/> was taken on: the entry's own, or a folder above it (a folder's
    /// href ends with <c>/</c>).
    /// </summary>
    private string RootOf(DavLock held, DavEntry entry, string path)
    {
        if (DavLockPaths.Comparer.Equals(held.Path, path))
            return entry.Href;
        var segments = held.Path.Length == 0 ? [] : held.Path.Split('/');
        return hrefs.Item(slug, segments, true);
    }
}
