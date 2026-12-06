using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// What a LOCK locks: an item there, or a name not there yet, where an empty file will be made (RFC 4918, §9.10.4).
/// Finder's own files, when the space throws them away, are locked without anything on the disk.
/// </summary>
/// <param name="IsFolder">A folder is locked (a depth-infinity lock covers what is below it).</param>
/// <param name="Slot">Where the empty file goes, when one must be made; else null.</param>
internal sealed record DavLockTarget(bool IsFolder, DavSlot? Slot)
{
    /// <summary>An empty file must be made before the lock answers.</summary>
    public bool MustCreate => Slot is not null;

    /// <summary>What the request locks, when it may lock it (<c>files.upload</c> there); else answered.</summary>
    public static async Task<DavLockTarget?> FindAsync(DavRequest request)
    {
        var (space, serverFiles) = (request.Space, request.Services.ServerFiles);
        if (DavMacFiles.Discards(space, request.Segments[^1]))
            return new DavLockTarget(false, null);
        if (DavPlaces.Find(space, request.Segments, serverFiles) is { } place)
        {
            var writable = !FileEndpoints.ProtectedFromWrites(place.Info.FullName, serverFiles, space.Work);
            if (writable && place.Access.Has(Rights.UploadFiles))
                return new DavLockTarget(place.IsFolder, null);
            await DavRights.RefuseAsync(request, "lock this");
            return null;
        }
        var slot = DavSlot.Find(request, request.Segments, out var free);
        if (slot is null)
        {
            await DavAnswers.TextAsync(request.Context, StatusCodes.Status409Conflict, DavAnswers.NoFolder);
            return null;
        }
        if (!free || slot.Taken || !slot.Parent.Access.Has(Rights.UploadFiles))
        {
            await DavRights.RefuseAsync(request, "add files");
            return null;
        }
        return new DavLockTarget(false, slot);
    }
}
