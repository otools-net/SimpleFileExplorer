using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Changes to an account's tree (<see cref="DrivePaths"/>, paths from its top): new folders, moves and renames
/// (<c>addParents</c> / <c>removeParents</c>), copies (a folder item by item: Drive copies files only), deletes into
/// Drive's trash. Drive lets a folder hold several items of one name, so SFE checks the names itself
/// (<see cref="PlaceAsync"/>): what it writes never shares its name with another item, so it is shown by its name.
/// My Drive, the shared drives and what is above them are never changed. Folders kept by path are forgotten for what
/// moves or goes.
/// </summary>
internal sealed class DriveWrites(GoogleDriveApi api, DrivePaths paths)
{
    public async Task<DriveFile> CreateFolderAsync(string path, CancellationToken cancellationToken)
    {
        var parent = await ParentAsync(path, cancellationToken);
        var name = await PlaceAsync(parent, NewFolder(path), cancellationToken);
        var made = await MakeFolderAsync(parent, name, cancellationToken);
        paths.Keep(path, new DriveFolder(made.Id, parent.DriveId));
        return made;
    }

    /// <summary>
    /// The folder at <paramref name="path"/>, made with those missing above it (an upload's folders).
    /// </summary>
    public async Task<DriveFolder> EnsureFolderAsync(string path, CancellationToken cancellationToken)
    {
        if (await paths.FolderAsync(path, cancellationToken) is { } folder)
            return folder;
        Changeable(path);
        var parent = await EnsureFolderAsync(RemotePaths.Parent(path), cancellationToken);
        var name = await PlaceAsync(parent, NewFolder(path), cancellationToken);
        var made = await MakeFolderAsync(parent, name, cancellationToken);
        return new DriveFolder(made.Id, parent.DriveId);
    }

    public async Task<DriveFile> MoveAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    )
    {
        var file = await SourceAsync(from, to, cancellationToken);
        if (from == to)
            return file;
        var parent = await ParentAsync(to, cancellationToken);
        var placing = new DrivePlacing(NameAt(from, to, file), file.IsFolder, conflict, file.Id);
        var name = await PlaceAsync(parent, placing, cancellationToken);
        var moved = await PutAsync(file, parent, new DriveMetadata(Name: name), cancellationToken);
        paths.Forget(from);
        return moved;
    }

    public async Task<DriveFile> CopyAsync(
        string from,
        string to,
        RemoteConflict conflict,
        CancellationToken cancellationToken
    )
    {
        var file = await SourceAsync(from, to, cancellationToken);
        var parent = await ParentAsync(to, cancellationToken);
        var name = await PlaceAsync(parent, new(NameAt(from, to, file), file.IsFolder, conflict), cancellationToken);
        var parentId = await RealIdAsync(parent, cancellationToken);
        var copy = file.IsFolder
            ? await CopyTreeAsync(file, parent, name, cancellationToken)
            : await api.CopyAsync(file.Id, new DriveMetadata(Name: name, Parents: [parentId]), cancellationToken);
        return copy;
    }

    /// <summary>Into Drive's trash (<c>trashed: true</c>), a folder with everything in it.</summary>
    public async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        Changeable(path);
        var file = (await paths.EntryAsync(path, cancellationToken))?.File
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item in Google Drive.");
        await api.UpdateAsync(file.Id, new DriveMetadata(Trashed: true), null, cancellationToken);
        paths.Forget(path);
    }

    /// <summary>
    /// Puts <paramref name="file"/> into <paramref name="parent"/> (when it isn't there) with
    /// <paramref name="metadata"/>: an upload's file taking its name.
    /// </summary>
    public async Task<DriveFile> PutAsync(
        DriveFile file,
        DriveFolder parent,
        DriveMetadata metadata,
        CancellationToken cancellationToken
    )
    {
        var parentId = await RealIdAsync(parent, cancellationToken);
        var leaves = file.Parents ?? [];
        (string, IReadOnlyList<string>)? parents = leaves.Contains(parentId) ? null : (parentId, leaves);
        return await api.UpdateAsync(file.Id, metadata, parents, cancellationToken);
    }

    /// <summary>
    /// The name an item gets in <paramref name="parent"/> by the choice for a name taken there (by an item other than
    /// the one placed): <see cref="RemoteErrorKind.Exists"/>, the next free one (<c>a (2).txt</c>), or the files of
    /// that name put in the trash (never a folder).
    /// </summary>
    public async Task<string> PlaceAsync(DriveFolder parent, DrivePlacing placing, CancellationToken cancellationToken)
    {
        var (name, isFolder, conflict, self) = placing;
        var taken = (await paths.NamedAsync(parent, name, cancellationToken)).Where(f => f.Id != self).ToList();
        if (taken.Count == 0)
            return name;
        if (conflict == RemoteConflict.Replace && !isFolder && taken.All(f => !f.IsFolder))
        {
            foreach (var other in taken)
                await api.UpdateAsync(other.Id, new DriveMetadata(Trashed: true), null, cancellationToken);
            return name;
        }
        if (conflict != RemoteConflict.KeepBoth)
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{name}” is already there.");

        foreach (var candidate in FileNames.KeepBothNames(name, isFolder))
        {
            if ((await paths.NamedAsync(parent, candidate, cancellationToken)).Count == 0)
                return candidate;
        }
        throw new RemoteStorageException(RemoteErrorKind.Exists, $"No free name for “{name}”.");
    }

    /// <summary>The folder a new item at <paramref name="path"/> goes into.</summary>
    public async Task<DriveFolder> ParentAsync(string path, CancellationToken cancellationToken)
    {
        Changeable(path);
        return await paths.FolderAsync(RemotePaths.Parent(path), cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such folder in Google Drive.");
    }

    /// <summary>
    /// The item moved or copied, checked: not one of the tops, not a folder going into itself.
    /// </summary>
    private async Task<DriveFile> SourceAsync(string from, string to, CancellationToken cancellationToken)
    {
        Changeable(from);
        Changeable(to);
        var file = (await paths.EntryAsync(from, cancellationToken))?.File
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item in Google Drive.");
        if (file.IsFolder && from != to && RemotePaths.IsInTree(to, from, StringComparison.Ordinal))
            throw new RemoteStorageException(RemoteErrorKind.Refused, "A folder cannot go into itself.");
        return file;
    }

    /// <summary>
    /// The name at the destination: the item's own when it keeps the name shown (a duplicate shown with its id,
    /// <see cref="DriveNames"/>, keeps its real name), else the one asked.
    /// </summary>
    private static DrivePlacing NewFolder(string path) => new(RemotePaths.NameOf(path), true, RemoteConflict.Fail);

    private static string NameAt(string from, string to, DriveFile file) =>
        RemotePaths.NameOf(from) == RemotePaths.NameOf(to) ? file.Name : RemotePaths.NameOf(to);

    /// <summary>
    /// A folder copied item by item, page after page of each folder, the names as they are (a copy without a name
    /// would be named "Copy of …").
    /// </summary>
    private async Task<DriveFile> CopyTreeAsync(
        DriveFile folder,
        DriveFolder parent,
        string name,
        CancellationToken cancellationToken
    )
    {
        var copy = await MakeFolderAsync(parent, name, cancellationToken);
        var source = new DriveFolder(folder.Id, folder.DriveId);
        var into = new DriveFolder(copy.Id, parent.DriveId);
        string? pageToken = null;
        do
        {
            var page = await api.ChildrenAsync(source, null, pageToken, cancellationToken);
            foreach (var child in page.Files ?? [])
            {
                if (child.IsFolder)
                    await CopyTreeAsync(child, into, child.Name, cancellationToken);
                else
                    await api.CopyAsync(child.Id, new DriveMetadata(child.Name, Parents: [copy.Id]), cancellationToken);
            }
            pageToken = page.NextPageToken;
        } while (pageToken is not null);
        return copy;
    }

    private async Task<DriveFile> MakeFolderAsync(DriveFolder parent, string name, CancellationToken cancellationToken)
    {
        var parentId = await RealIdAsync(parent, cancellationToken);
        var metadata = new DriveMetadata(Name: name, MimeType: DriveFile.FolderType, Parents: [parentId]);
        return await api.CreateAsync(metadata, cancellationToken);
    }

    private async Task<string> RealIdAsync(DriveFolder folder, CancellationToken cancellationToken) =>
        await paths.RealIdAsync(folder, cancellationToken)
        ?? throw new RemoteStorageException(RemoteErrorKind.Unavailable, "Google Drive didn't tell My Drive's id.");

    /// <summary>My Drive, the shared drives and what is above them are shown, never changed.</summary>
    private static void Changeable(string path)
    {
        var parent = RemotePaths.Parent(path);
        if (path.Length == 0 || DrivePaths.IsAboveDrives(parent) || parent == DrivePaths.SharedDrives)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "My Drive and the shared drives can't be changed from SFE, only what is in them."
            );
        }
    }
}
