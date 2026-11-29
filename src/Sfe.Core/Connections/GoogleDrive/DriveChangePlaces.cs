namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Drive's changes in the paths SFE shows, for one read of them. Drive tells a file by id with its parent's id: its
/// path is its folders' names up to My Drive or its shared drive, each found by id once per read, and its shown name
/// asked among the items of its folder sharing its name (<see cref="DriveNames"/>). What is gone (deleted, in the
/// trash, no longer shared), outside the connection's root folder or in no folder SFE shows (shared with the account
/// only) is a change by id (<see cref="RemoteChange.GoneById"/>): the index drops it when it holds it. A folder's
/// change is the folder only (Drive doesn't tell what it holds): <see cref="RemoteChange.Unlisted"/>.
/// </summary>
internal sealed class DriveChangePlaces(GoogleDriveApi api, DrivePaths paths, string root)
{
    /// <summary>The most folders above an item followed: past it, the item is taken as outside the tree.</summary>
    public const int MaxDepth = 100;

    private readonly Dictionary<string, (string Path, DriveFolder Folder)?> _folders = new(StringComparer.Ordinal);
    private readonly HashSet<string> _tops = new(StringComparer.Ordinal);
    private bool _topsKnown;

    /// <summary>The change as SFE tells it; null for what SFE doesn't show (a shared drive's own settings).</summary>
    public async Task<RemoteChange?> PlaceAsync(DriveChange change, CancellationToken cancellationToken)
    {
        if (change.ChangeType == "drive")
            return null;
        var file = change.File;
        var id = file?.Id ?? change.FileId;
        if (id is null)
            return null;
        if (change.Removed || file is null || file.Trashed)
            return RemoteChange.GoneById(id);

        await KnowTopsAsync(cancellationToken);
        // My Drive and the shared drives themselves: shown, never changed through SFE.
        if (_tops.Contains(file.Id))
            return null;
        if (await PathOfAsync(file, 0, cancellationToken) is not { } path || Relative(path) is not { } relative)
            return RemoteChange.GoneById(id);
        var entry = new DriveEntry(RemotePaths.NameOf(path), null, file, DrivePaths.ReadOnlyOf(file));
        return new RemoteChange(relative, GoogleDriveStorage.ToItemAt(relative, entry), Unlisted: file.IsFolder);
    }

    /// <summary>The path of an item from the top of the tree; null when it is in no folder SFE shows.</summary>
    private async Task<string?> PathOfAsync(DriveFile file, int depth, CancellationToken cancellationToken)
    {
        if (file.Parents is not [var parentId, ..] || depth > MaxDepth)
            return null;
        if (await FolderAsync(parentId, depth + 1, cancellationToken) is not var (folderPath, folder))
            return null;
        return $"{folderPath}/{await ShownNameAsync(folder, file, cancellationToken)}";
    }

    /// <summary>A folder by its id: its path and how queries name it; null when SFE doesn't show it.</summary>
    private async Task<(string Path, DriveFolder Folder)?> FolderAsync(
        string id,
        int depth,
        CancellationToken cancellationToken
    )
    {
        if (_folders.TryGetValue(id, out var known))
            return known;
        var file = await api.FileAsync(id, cancellationToken);
        (string, DriveFolder)? found = null;
        if (file is { IsFolder: true, Trashed: false } && await PathOfAsync(file, depth, cancellationToken) is { } path)
        {
            found = (path, new DriveFolder(file.Id, file.DriveId));
            paths.Keep(path, found.Value.Item2);
        }
        _folders[id] = found;
        return found;
    }

    /// <summary>My Drive (its real id: <c>root</c> in queries only) and the shared drives, once per read.</summary>
    private async Task KnowTopsAsync(CancellationToken cancellationToken)
    {
        if (_topsKnown)
            return;
        _topsKnown = true;
        if (await api.FileAsync("root", cancellationToken) is { } myDrive)
            Top(myDrive.Id, DrivePaths.MyDrive, new DriveFolder("root", null));
        foreach (var drive in await paths.SharedDrivesAsync(cancellationToken))
            Top(drive.Folder!.Id, $"{DrivePaths.SharedDrives}/{drive.Name}", drive.Folder);
    }

    private void Top(string id, string path, DriveFolder folder)
    {
        _folders[id] = (path, folder);
        _tops.Add(id);
    }

    /// <summary>The name an item is shown by in its folder: with (the start of) its id when others share it.</summary>
    private async Task<string> ShownNameAsync(DriveFolder folder, DriveFile file, CancellationToken cancellationToken)
    {
        if (DriveNames.NeedsWholeId(file.Name))
            return DriveNames.WithWholeId(file.Name, file.Id);
        var named = await paths.NamedAsync(folder, file.Name, cancellationToken);
        if (named.All(f => f.Id != file.Id))
            named.Add(file);
        if (named.Count == 1)
            return file.Name;
        var shown = DriveNames.Shown([.. named.Select(f => (f.Id, f.Name))]);
        return shown[named.FindIndex(f => f.Id == file.Id)];
    }

    /// <summary>A path from the top made relative to the connection's root folder; null when outside it.</summary>
    private string? Relative(string path) =>
        root.Length == 0 ? path
        : path.StartsWith(root + "/", StringComparison.Ordinal) ? path[(root.Length + 1)..]
        : null;
}
