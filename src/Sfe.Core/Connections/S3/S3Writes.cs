namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Changes in a bucket, paths from its top: a new folder (its marker), moves and renames (a copy, then the source
/// deleted: S3 can't rename), copies, deletes (for good: S3 has no trash, a versioned bucket keeps the old versions
/// out of SFE's sight). A folder's are its objects' (<see cref="S3Trees"/>).
/// </summary>
internal sealed class S3Writes(S3Objects objects, S3Places places, S3Trees trees, S3Copies copies, S3Limits limits)
{
    /// <summary>A new folder, its parent being there; <see cref="RemoteErrorKind.Exists"/> when something is.</summary>
    public async Task<S3Entry> CreateFolderAsync(string full, CancellationToken cancellationToken)
    {
        if (await places.EntryAsync(full, cancellationToken) is not null)
        {
            var name = RemotePaths.NameOf(full);
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{name}” is already there.");
        }
        await places.CheckFolderAsync(RemotePaths.Parent(full), cancellationToken);
        await objects.PutAsync(S3Entry.PrefixOf(full), null, 0, cancellationToken);
        return new S3Entry(full, true);
    }

    /// <summary>Moves or copies an item; <paramref name="from"/> and <paramref name="to"/> from the bucket's
    /// top.</summary>
    public async Task<S3Entry> RelocateAsync(
        string from,
        string to,
        RemoteConflict conflict,
        bool move,
        CancellationToken cancellationToken
    )
    {
        var source = await places.EntryAsync(from, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item in the S3 storage.");
        if (source.IsFolder && RemotePaths.IsInTree(to, from, StringComparison.Ordinal) && to != from)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "A folder cannot go into itself.");
        if (move && to == from)
            return source;
        if (RemotePaths.Parent(to) != RemotePaths.Parent(from))
            await places.CheckFolderAsync(RemotePaths.Parent(to), cancellationToken);
        var target = await places.PlaceAsync(to, conflict, source.IsFolder, cancellationToken);

        if (source.IsFolder)
            await RelocateFolderAsync(source, target, move, cancellationToken);
        else
            await RelocateFileAsync(source, target, move, cancellationToken);
        if (move)
            await trees.KeepFolderAsync(RemotePaths.Parent(from), cancellationToken);
        return source with { Path = target };
    }

    /// <summary>For good; a folder with everything in it (within <see cref="S3Limits.DeleteItems"/>).</summary>
    public async Task DeleteAsync(string full, CancellationToken cancellationToken)
    {
        var entry = await places.EntryAsync(full, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such item in the S3 storage.");
        if (entry.IsFolder)
        {
            var items = await trees.CollectAsync(entry.Key, limits.DeleteItems, "deletes", cancellationToken);
            await trees.DeleteAsync(items.Select(i => i.Key), cancellationToken);
        }
        else
        {
            await objects.DeleteAsync(entry.Key, cancellationToken);
        }
        await trees.KeepFolderAsync(RemotePaths.Parent(full), cancellationToken);
    }

    private async Task RelocateFileAsync(S3Entry source, string to, bool move, CancellationToken cancellationToken)
    {
        await copies.CopyAsync(new S3Object(source.Key, source.Size ?? 0, source.Modified), to, cancellationToken);
        if (move)
            await objects.DeleteAsync(source.Key, cancellationToken);
    }

    private async Task RelocateFolderAsync(S3Entry source, string to, bool move, CancellationToken cancellationToken)
    {
        var items = await trees.CollectAsync(source.Key, limits.TreeItems, "copies", cancellationToken);
        var target = S3Entry.PrefixOf(to);
        await trees.CopyAsync(items, source.Key, target, cancellationToken);
        if (!move)
            return;
        try
        {
            await trees.DeleteAsync(items.Select(i => i.Key), cancellationToken);
        }
        catch (RemoteStorageException error)
        {
            throw new RemoteStorageException(
                error.Kind,
                "The folder was copied to its new place, but some of its items are still in the old one.",
                error.RetryAfter,
                error
            );
        }
    }
}
