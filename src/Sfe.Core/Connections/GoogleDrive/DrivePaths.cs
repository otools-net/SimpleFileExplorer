namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Paths of an account's tree, as SFE shows it, resolved to Drive's items: at the top <see cref="MyDrive"/> (Drive's
/// <c>root</c>) and <see cref="SharedDrives"/>, holding each shared drive the account sees; below, the items by the
/// names <see cref="DriveNames"/> shows. Folders found are kept in <see cref="DriveFolderIds"/>. Paths here start at
/// the top of the tree (the connection's root folder already added).
/// </summary>
internal sealed class DrivePaths(GoogleDriveApi api, DriveFolderIds folders, string account)
{
    public const string MyDrive = "My Drive";
    public const string SharedDrives = "Shared drives";

    /// <summary>The folders above the account's own: shown, never changed.</summary>
    public static bool IsAboveDrives(string path) => path is "" or SharedDrives;

    /// <summary>The item at <paramref name="path"/>; null when there is none, or several of that name.</summary>
    public async Task<DriveEntry?> EntryAsync(string path, CancellationToken cancellationToken)
    {
        if (IsAboveDrives(path))
            return new DriveEntry(RemotePaths.NameOf(path), null, null, ReadOnly: true);
        if (path == MyDrive)
            return new DriveEntry(MyDrive, new DriveFolder("root", null), null, ReadOnly: false);
        if (RemotePaths.Parent(path) == SharedDrives)
            return await SharedDriveAsync(RemotePaths.NameOf(path), cancellationToken);

        if (await FolderAsync(RemotePaths.Parent(path), cancellationToken) is not { } parent)
            return null;
        var name = RemotePaths.NameOf(path);
        if (await ChildAsync(parent, name, cancellationToken) is not { } file)
            return null;
        var folder = file.IsFolder ? new DriveFolder(file.Id, parent.DriveId) : null;
        if (folder is not null)
            folders.Keep(account, path, folder);
        return new DriveEntry(name, folder, file, ReadOnlyOf(file));
    }

    /// <summary>The Drive folder at <paramref name="path"/>; null when it is none (or above the drives).</summary>
    public async Task<DriveFolder?> FolderAsync(string path, CancellationToken cancellationToken)
    {
        if (IsAboveDrives(path))
            return null;
        if (folders.Find(account, path) is { } kept)
            return kept;
        return (await EntryAsync(path, cancellationToken))?.Folder;
    }

    /// <summary>The shared drives the account sees, by the names shown for them.</summary>
    public async Task<IReadOnlyList<DriveEntry>> SharedDrivesAsync(CancellationToken cancellationToken)
    {
        var drives = await api.SharedDrivesAsync(cancellationToken);
        var shown = DriveNames.Shown([.. drives.Select(d => (d.Id, d.Name))]);
        return
        [
            .. drives.Select(
                (drive, i) =>
                    new DriveEntry(
                        shown[i],
                        new DriveFolder(drive.Id, drive.Id),
                        null,
                        ReadOnly: drive.Capabilities?.CanAddChildren == false
                    )
            ),
        ];
    }

    /// <summary>Keeps a folder made or moved at <paramref name="path"/>.</summary>
    public void Keep(string path, DriveFolder folder) => folders.Keep(account, path, folder);

    /// <summary>Forgets the folders kept at <paramref name="path"/> and below (moved, renamed, trashed).</summary>
    public void Forget(string path) => folders.ForgetTree(account, path);

    /// <summary>
    /// A folder's own id: My Drive's is <c>root</c> in queries, its real one in the items' <c>parents</c>.
    /// </summary>
    public async Task<string?> RealIdAsync(DriveFolder folder, CancellationToken cancellationToken) =>
        folder.Id == "root" ? (await api.FileAsync("root", cancellationToken))?.Id : folder.Id;

    /// <summary>The items of <paramref name="parent"/> named exactly <paramref name="name"/>.</summary>
    public async Task<List<DriveFile>> NamedAsync(DriveFolder parent, string name, CancellationToken cancellationToken)
    {
        var named = new List<DriveFile>();
        string? pageToken = null;
        do
        {
            var page = await api.ChildrenAsync(parent, name, pageToken, cancellationToken);
            named.AddRange((page.Files ?? []).Where(f => string.Equals(f.Name, name, StringComparison.Ordinal)));
            pageToken = page.NextPageToken;
        } while (pageToken is not null);
        return named;
    }

    public static bool ReadOnlyOf(DriveFile file) =>
        file.IsFolder ? file.Capabilities?.CanAddChildren == false : file.Capabilities?.CanEdit == false;

    private async Task<DriveEntry?> SharedDriveAsync(string name, CancellationToken cancellationToken)
    {
        var entry = (await SharedDrivesAsync(cancellationToken)).FirstOrDefault(d => d.Name == name);
        if (entry?.Folder is { } folder)
            folders.Keep(account, $"{SharedDrives}/{name}", folder);
        return entry;
    }

    /// <summary>
    /// The item of <paramref name="parent"/> shown as <paramref name="shown"/>: the one of that name, else the one
    /// whose id the shown name carries (<see cref="DriveNames"/>).
    /// </summary>
    private async Task<DriveFile?> ChildAsync(DriveFolder parent, string shown, CancellationToken cancellationToken)
    {
        var named = await NamedAsync(parent, shown, cancellationToken);
        if (named.Count == 1 && !DriveNames.NeedsWholeId(named[0].Name))
            return named[0];
        if (DriveNames.Parse(shown) is not var (name, id))
            return null;

        var ofId = (await NamedAsync(parent, name, cancellationToken))
            .Where(f => f.Id.StartsWith(id, StringComparison.Ordinal))
            .ToList();
        if (ofId.Count == 1)
            return ofId[0];
        // A name with look-alike characters carries the whole id.
        var file = await api.FileAsync(id, cancellationToken);
        if (file is not { Trashed: false } || DriveNames.WithWholeId(file.Name, file.Id) != shown)
            return null;
        var parentId = await RealIdAsync(parent, cancellationToken);
        return parentId is not null && file.Parents?.Contains(parentId) == true ? file : null;
    }
}
