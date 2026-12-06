using Otools.Net.Sfe.Api.Endpoints.FileManagement;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// Where a WebDAV write puts an item (the address of a PUT, a MKCOL, or a MOVE or COPY's destination): the folder it
/// goes into, its name, and what is there now.
/// </summary>
/// <param name="Parent">The folder, which the request sees.</param>
/// <param name="Name">The item's name.</param>
/// <param name="Segments">The names from the space's top to the item.</param>
/// <param name="Existing">The item there now, when the request sees it.</param>
internal sealed record DavSlot(DavPlace Parent, string Name, IReadOnlyList<string> Segments, DavPlace? Existing)
{
    /// <summary>Its full path.</summary>
    public string Full => Path.Join(Parent.Info.FullName, Name);

    /// <summary>Its path in the space.</summary>
    public string Relative => Parent.Relative.Length == 0 ? Name : $"{Parent.Relative}/{Name}";

    /// <summary>Something has the name on the disk, seen by the request or not.</summary>
    public bool Taken => File.Exists(Full) || Directory.Exists(Full);

    /// <summary>
    /// Where the item goes, the folder already there and seen (null otherwise: RFC 4918 answers 409). Never the
    /// space's top, a name SFE writes with, nor a folder of the server's own files or behind a read-only link
    /// (<paramref name="writable"/> false).
    /// </summary>
    public static DavSlot? Find(DavRequest request, IReadOnlyList<string> segments, out bool writable)
    {
        writable = false;
        if (segments.Count == 0)
            return null;
        var (space, serverFiles) = (request.Space, request.Services.ServerFiles);
        var above = segments.Take(segments.Count - 1).ToList();
        if (DavPlaces.Find(space, above, serverFiles) is not { IsFolder: true } parent)
            return null;
        var slot = new DavSlot(parent, segments[^1], segments, DavPlaces.Find(space, segments, serverFiles));
        writable =
            !DavPlaces.IsBeingWritten(slot.Name)
            && !FileEndpoints.ProtectedFromWrites(parent.Info.FullName, serverFiles, space.Work)
            && !FileEndpoints.ProtectedFromWrites(slot.Full, serverFiles, space.Work);
        return slot;
    }
}
