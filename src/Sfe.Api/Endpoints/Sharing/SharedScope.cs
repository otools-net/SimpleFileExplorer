using System.Globalization;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What one guest request of a public share may reach (agents/docs/features/public-shares.md, §3): the share's target
/// in its space, as its owner may view and share it now. A path a guest sends is relative to the target (a folder), or
/// starts with an item's position (a share of items), or is a file's id in the index (a link to a collection, whose
/// files are read from the collection at each request: <see cref="ResolveAsync"/>); it must stay at or below that target both as the file system
/// names it and where it really is (links, junctions, 8.3 names), never reach the server's files or a work folder, and
/// go into sub-folders only when the share shows them. Anything else answers as missing.
/// </summary>
internal sealed class SharedScope(
    GuestShare share,
    AccessState owner,
    LibraryPaths paths,
    ServerFiles serverFiles,
    WorkFolder work,
    IServiceProvider library
)
{
    /// <summary>The share's space's own services (its browser, thumbnails, zips).</summary>
    public IServiceProvider Library => library;

    /// <summary>The share as read for this request.</summary>
    public GuestShare Share => share;

    /// <summary>The owner's access now, in the share's space.</summary>
    public AccessState Owner => owner;

    /// <summary>The share's space's paths.</summary>
    public LibraryPaths Paths => paths;

    /// <summary>The server's own files (never served).</summary>
    public ServerFiles ServerFiles => serverFiles;

    /// <summary>The space's work folder (never served).</summary>
    public WorkFolder Work => work;

    /// <summary>
    /// A link to a collection: the collection as <see cref="SharedGate"/> found it for this request (there, and still
    /// its owner's); null for other links.
    /// </summary>
    public CollectionInfo? Collection { get; set; }

    /// <summary>
    /// The place a guest's <paramref name="path"/> names, as <see cref="Resolve"/> answers it; for a link to a
    /// collection, the file of that id when it is one of the collection's files now that its owner sees and shares.
    /// </summary>
    public async Task<SharedPlace?> ResolveAsync(string? path, CancellationToken cancellationToken)
    {
        if (!share.IsCollection)
            return Resolve(path);
        if (
            Collection is not { } collection
            || !int.TryParse(path, NumberStyles.None, CultureInfo.InvariantCulture, out var fileId)
        )
        {
            return null;
        }
        var files = library.GetRequiredService<CollectionFiles>();
        var full = await files.FullPathAsync(collection.Id, fileId, owner.Visible(), cancellationToken);
        return full is null ? null : CollectionPlace(new CollectionFile(fileId, full));
    }

    /// <summary>
    /// The place of a file of the link's collection, checked as any path (the owner views and shares it there now, it
    /// is a file on the disk, outside the server's files); its guest path is its id. Null otherwise.
    /// </summary>
    public SharedPlace? CollectionPlace(CollectionFile file)
    {
        if (!share.IsCollection || paths.ToRelative(file.FullPath) is not { Length: > 0 } relative)
            return null;
        var place = Place(relative, file.FileId.ToString(CultureInfo.InvariantCulture), string.Empty);
        return place is { IsFolder: false } ? place : null;
    }

    /// <summary>
    /// The place a guest's <paramref name="path"/> names, when the share gives it and its owner may view and share it
    /// there now; null otherwise (missing, hidden, outside the share: the same answer).
    /// </summary>
    public SharedPlace? Resolve(string? path)
    {
        // Nothing of a drop link's folder is ever given to its guests; a collection's files are found by id only.
        if (share.IsDrop || share.IsCollection || LibraryPaths.NormalizeRelative(path) is not { } guest)
            return null;
        if (BaseOf(guest) is not var (target, prefix, below))
            return null;
        if (share.Kind == PublicShareKind.File && below.Length > 0)
            return null;
        return Place(target, prefix, below);
    }

    /// <summary>
    /// The share's own file or folder (not a share of items), checked as <see cref="Resolve"/> checks any path; null
    /// when it is gone or the owner may no longer share it. <paramref name="gone"/> tells the first case: the target is
    /// missing from a folder that is there (a drive that is not there at the moment ends nothing).
    /// </summary>
    public SharedPlace? Target(out bool gone)
    {
        gone = false;
        if (share.Path is not { Length: > 0 } target || !paths.TryResolve(target, out var full))
            return null;
        if (!Directory.Exists(full) && !File.Exists(full))
        {
            gone = Path.GetDirectoryName(full) is { } parent && Directory.Exists(parent);
            return null;
        }
        return Place(target, string.Empty, string.Empty);
    }

    /// <summary>The place of <paramref name="item"/> of a share of items, checked as any path; null otherwise.</summary>
    public SharedPlace? Item(GuestShareItem item) =>
        share.Kind == PublicShareKind.Items ? Place(item.Path, PositionOf(item), string.Empty) : null;

    /// <summary>
    /// A drop link whose folder is there, inside the share's checks, and where its owner may upload now (folder
    /// rules as they are now).
    /// </summary>
    public bool MayReceive() =>
        share.IsDrop
        && Target(out _) is { IsFolder: true } target
        && owner.Check(paths, target.Relative, Rights.UploadFiles) == PathVerdict.Allowed;

    /// <summary>Whether the owner may download at <paramref name="place"/> and the share lets guests download.</summary>
    public bool MayDownload(SharedPlace place) =>
        share.AllowDownload && owner.Check(paths, place.Relative, Rights.Download) == PathVerdict.Allowed;

    /// <summary>The name of an item in the guests' paths: its position.</summary>
    public static string PositionOf(GuestShareItem item) => item.Position.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The root-relative path the guest's path starts from, the start of the guest's path naming it (an item's
    /// position, else empty) and the rest; null when it names nothing of the share.
    /// </summary>
    private (string Target, string Prefix, string Below)? BaseOf(string guest)
    {
        if (share.Kind != PublicShareKind.Items)
            return share.Path is { Length: > 0 } target ? (target, string.Empty, guest) : null;

        var slash = guest.IndexOf('/');
        var first = slash < 0 ? guest : guest[..slash];
        if (!int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var position))
            return null;
        var item = share.Items.FirstOrDefault(i => i.Position == position);
        return item is null ? null : (item.Path, PositionOf(item), slash < 0 ? string.Empty : guest[(slash + 1)..]);
    }

    /// <summary>
    /// The place <paramref name="rest"/> below <paramref name="target"/> (root-relative), when every check passes.
    /// </summary>
    private SharedPlace? Place(string target, string prefix, string rest)
    {
        var joined = rest.Length == 0 ? target : target + "/" + rest;
        if (
            target.Length == 0
            || !paths.TryResolve(target, out var targetFull)
            || !paths.TryResolve(joined, out var full)
            || paths.ToRelative(targetFull) is not { Length: > 0 } targetRelative
            || paths.ToRelative(full) is not { } relative
            || !FolderPolicy.IsSameOrBelow(relative, targetRelative)
        )
        {
            return null;
        }

        var isFolder = Directory.Exists(full);
        if (!isFolder && !File.Exists(full))
            return null;
        var below = relative.Length == targetRelative.Length ? string.Empty : relative[(targetRelative.Length + 1)..];
        if (!StaysInside(full, targetFull, below, isFolder) || !OwnerShares(relative))
            return null;
        var shown =
            prefix.Length == 0 ? below
            : below.Length == 0 ? prefix
            : prefix + "/" + below;
        return new SharedPlace(relative, full, isFolder, shown, below.Length == 0);
    }

    /// <summary>
    /// Where <paramref name="full"/> really is stays at or below where the target really is, outside the server's
    /// files and work folders, and (without sub-folders) no deeper than the target's own files.
    /// </summary>
    private bool StaysInside(string full, string targetFull, string below, bool isFolder)
    {
        string real;
        string realTarget;
        try
        {
            real = LibraryPaths.RealPath(full);
            realTarget = LibraryPaths.RealPath(targetFull);
            if (serverFiles.ContainsReal(real) || work.Contains(real))
                return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }

        if (!LibraryPaths.IsSameOrInside(real, realTarget))
            return false;
        if (share.ShowSubfolders || below.Length == 0)
            return true;
        // Without sub-folders: the target's own files only, wherever a link inside it leads.
        var realBelow = Path.GetRelativePath(realTarget, real);
        return !isFolder && !below.Contains('/') && !realBelow.Contains(Path.DirectorySeparatorChar);
    }

    /// <summary>The owner may still view and share at <paramref name="relative"/> (folder rules as they are now).</summary>
    private bool OwnerShares(string relative) =>
        owner.Check(paths, relative, Rights.ViewFiles) == PathVerdict.Allowed
        && owner.Check(paths, relative, Rights.Share) == PathVerdict.Allowed;
}

/// <summary>A place a guest may reach in a public share.</summary>
/// <param name="Relative">Its path from the space's root, as the file system names it.</param>
/// <param name="FullPath">Its full path on the disk.</param>
/// <param name="IsFolder">A folder (else a file).</param>
/// <param name="Shown">Its path as the guest names it: from the share's folder, or from an item's position.</param>
/// <param name="IsTarget">The share's own file or folder, or one of its items, itself.</param>
internal sealed record SharedPlace(string Relative, string FullPath, bool IsFolder, string Shown, bool IsTarget);
