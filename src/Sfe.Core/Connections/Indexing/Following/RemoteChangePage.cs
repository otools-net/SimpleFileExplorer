using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Connections.Indexing.Following;

/// <summary>
/// A page of a provider's changes written into the index, inside the reader's transaction, in the provider's order.
/// Changes told by path (Dropbox) go to <see cref="RemoteIndexWriter"/> as they are. A provider addressing items by
/// id (Google Drive) tells less, so the index fills in what it holds: a deletion told by id alone is found where its
/// row is; a folder met at a new path while its row (by its id) is elsewhere takes its rows with it
/// (<see cref="RemoteTreeMoves"/>: the provider tells the folder only, not what it holds); a folder new to the index
/// whose items the changes don't bring (<see cref="RemoteChange.Unlisted"/>) is left to list
/// (<see cref="RemoteDirectory.Pending"/>, <see cref="ListingDue"/>).
/// </summary>
internal sealed class RemoteChangePage(SfeDbContext db, RemoteIndexScope scope)
{
    private RemoteIndexWriter _writer = null!;

    /// <summary>Paths left out of the index: longer than it stores.</summary>
    public List<string> TooLong { get; } = [];

    /// <summary>The changes as written, with the paths the index found for them (for those watching folders).</summary>
    public List<RemoteChange> Written { get; } = [];

    /// <summary>Where the folders moved by id were (their listings changed too).</summary>
    public List<string> MovedFrom { get; } = [];

    /// <summary>A folder was left to list: the reader lists it after the changes.</summary>
    public bool ListingDue { get; private set; }

    public async Task WriteAsync(IReadOnlyList<RemoteChange> changes, CancellationToken cancellationToken)
    {
        _writer = await WriterAsync(changes, cancellationToken);
        foreach (var change in changes)
        {
            var placed = await PlaceAsync(change, cancellationToken);
            if (placed is null)
                continue;
            if (placed.Item is { IsFolder: true } folder && await MovedByIdAsync(folder, cancellationToken))
                _writer = await WriterAsync(changes, cancellationToken);
            var toList =
                placed.Unlisted
                && placed.Item is { IsFolder: true }
                && !await HeldAsync(placed.Path, cancellationToken);
            await _writer.ApplyAsync(placed, cancellationToken);
            if (toList)
                await LeaveToListAsync(placed.Path, cancellationToken);
            Written.Add(placed);
        }
        TooLong.AddRange(_writer.TooLong);
    }

    /// <summary>The change with its path; null for a deletion told by id of something the index doesn't hold.</summary>
    private async Task<RemoteChange?> PlaceAsync(RemoteChange change, CancellationToken cancellationToken)
    {
        if (change is not { Item: null, Path: "", Id: { } id })
            return change;
        var connection = scope.ConnectionId;
        var file = await db
            .RemoteFiles.Where(f => f.ConnectionId == connection && f.ProviderId == id && !f.Removed)
            .Select(f => f.DisplayPath)
            .FirstOrDefaultAsync(cancellationToken);
        var path = file ?? await FolderPathAsync(id, cancellationToken);
        return path is { Length: > 0 } ? change with { Path = path } : null;
    }

    /// <summary>
    /// A folder whose row (by its id) is at another path: its rows and those below take the new one, saved first,
    /// and the rows read so far forgotten (they hold the old paths).
    /// </summary>
    private async Task<bool> MovedByIdAsync(RemoteItem folder, CancellationToken cancellationToken)
    {
        if (RemoteIndexKeys.IdOf(folder) is not { } id || await FolderPathAsync(id, cancellationToken) is not { } from)
            return false;
        if (from.Length == 0 || Key(from) == Key(folder.Path) || RemoteTrees.IsInTree(Key(folder.Path), Key(from)))
            return false;
        TooLong.AddRange(_writer.TooLong);
        await db.SaveChangesAsync(cancellationToken);
        await RemoteTreeMoves.MoveAsync(db, scope, (from, folder), cancellationToken);
        db.ChangeTracker.Clear();
        MovedFrom.Add(from);
        return true;
    }

    /// <summary>A folder the index holds at that path (saved or written in this page).</summary>
    private async Task<bool> HeldAsync(string path, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        var (connection, key) = (scope.ConnectionId, Key(path));
        return await db.RemoteDirectories.AnyAsync(
            d => d.ConnectionId == connection && d.FullName == key && !d.Removed,
            cancellationToken
        );
    }

    private async Task LeaveToListAsync(string path, CancellationToken cancellationToken)
    {
        var folder = await _writer.FolderAsync(path, cancellationToken);
        (folder.Pending, folder.Listed) = (true, false);
        ListingDue = true;
    }

    private Task<string?> FolderPathAsync(string id, CancellationToken cancellationToken)
    {
        var connection = scope.ConnectionId;
        return db
            .RemoteDirectories.Where(d => d.ConnectionId == connection && d.ProviderId == id && !d.Removed)
            .Select(d => d.DisplayPath)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<RemoteIndexWriter> WriterAsync(
        IReadOnlyList<RemoteChange> changes,
        CancellationToken cancellationToken
    )
    {
        var writer = new RemoteIndexWriter(db, scope);
        await writer.LoadAsync([.. changes.Select(c => c.Item).OfType<RemoteItem>()], cancellationToken);
        return writer;
    }

    private string Key(string path) => RemoteIndexKeys.Key(path, scope.CaseInsensitive);
}
