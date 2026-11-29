namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// What changed in Google Drive under a connection's root folder, for the index (agents/docs/features/google-drive.md):
/// Drive's changes API, one corpus per part of the tree the root covers (My Drive: the account's own changes; each
/// shared drive: its <c>driveId</c>), a page of each per read, in the cursor (<see cref="DriveChangeCursor"/>). The
/// changes are told in SFE's paths by <see cref="DriveChangePlaces"/>. A token Drive refuses, or the shared drives
/// followed changing (one added, gone, renamed), is a reset: the index lists everything again.
/// </summary>
internal sealed class DriveChanges(GoogleDriveApi api, DrivePaths paths, string root)
{
    /// <summary>A cursor for now, and no change.</summary>
    public async Task<RemoteChanges> StartAsync(CancellationToken cancellationToken)
    {
        var mine = CoversMyDrive ? await api.StartPageTokenAsync(null, cancellationToken) : null;
        var drives = new Dictionary<string, DriveCorpusToken>(StringComparer.Ordinal);
        foreach (var drive in await DrivesAsync(cancellationToken))
        {
            var token = await api.StartPageTokenAsync(drive.Folder!.Id, cancellationToken);
            drives[drive.Folder.Id] = new DriveCorpusToken(token, drive.Name);
        }
        return new RemoteChanges([], new DriveChangeCursor(mine, drives, CoversAllDrives).Write());
    }

    public async Task<RemoteChanges> ReadAsync(string text, CancellationToken cancellationToken)
    {
        DriveChangeCursor cursor;
        try
        {
            cursor = DriveChangeCursor.Read(text);
        }
        catch (RemoteStorageException)
        {
            return new RemoteChanges([], text, Reset: true);
        }
        if (cursor.AllDrives && !SameDrives(cursor, await paths.SharedDrivesAsync(cancellationToken)))
            return new RemoteChanges([], text, Reset: true);

        var places = new DriveChangePlaces(api, paths, root);
        var changes = new List<RemoteChange>();
        var more = false;
        try
        {
            var mine = cursor.Mine;
            if (mine is not null)
                (mine, more) = await PageAsync(mine, null, (places, changes), cancellationToken);
            var drives = new Dictionary<string, DriveCorpusToken>(StringComparer.Ordinal);
            foreach (var (id, corpus) in cursor.Drives)
            {
                var (token, left) = await PageAsync(corpus.Token, id, (places, changes), cancellationToken);
                drives[id] = corpus with { Token = token };
                more |= left;
            }
            return new RemoteChanges(changes, (cursor with { Mine = mine, Drives = drives }).Write(), more);
        }
        catch (RemoteStorageException error) when (error.Kind is RemoteErrorKind.Refused or RemoteErrorKind.NotFound)
        {
            // A page token Drive no longer takes, or a shared drive the account no longer sees.
            return new RemoteChanges([], text, Reset: true);
        }
    }

    /// <summary>A page of one corpus's changes: the token to ask from next, and whether more pages wait.</summary>
    private async Task<(string Token, bool More)> PageAsync(
        string token,
        string? driveId,
        (DriveChangePlaces Places, List<RemoteChange> Into) to,
        CancellationToken cancellationToken
    )
    {
        var page = await api.ChangesAsync(token, driveId, cancellationToken);
        foreach (var change in page.Changes ?? [])
        {
            if (await to.Places.PlaceAsync(change, cancellationToken) is { } placed)
                to.Into.Add(placed);
        }
        if (page.NextPageToken is { } next)
            return (next, true);
        return (
            page.NewStartPageToken
                ?? throw new RemoteStorageException(RemoteErrorKind.Unavailable, "Google Drive gave no change token."),
            false
        );
    }

    private bool CoversMyDrive => root.Length == 0 || RemotePaths.IsInTree(root, DrivePaths.MyDrive, Ordinal);

    private bool CoversAllDrives => root is "" or DrivePaths.SharedDrives;

    /// <summary>The shared drives whose changes the root folder needs: all, the one it is in, or none.</summary>
    private async Task<IReadOnlyList<DriveEntry>> DrivesAsync(CancellationToken cancellationToken)
    {
        if (CoversAllDrives)
            return await paths.SharedDrivesAsync(cancellationToken);
        if (!RemotePaths.IsInTree(root, DrivePaths.SharedDrives, Ordinal))
            return [];
        var top = string.Join('/', root.Split('/')[..2]);
        return await paths.EntryAsync(top, cancellationToken) is { Folder: not null } drive
            ? [drive]
            : throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such shared drive in Google Drive.");
    }

    private static bool SameDrives(DriveChangeCursor cursor, IReadOnlyList<DriveEntry> now) =>
        now.Count == cursor.Drives.Count
        && now.All(d => cursor.Drives.TryGetValue(d.Folder!.Id, out var known) && known.Name == d.Name);

    private const StringComparison Ordinal = StringComparison.Ordinal;
}
