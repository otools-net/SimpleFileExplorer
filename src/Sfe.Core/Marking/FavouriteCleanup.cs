using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// Removes the favourites of deleted accounts from a library's index: those of its files (<see cref="FileMark"/>), of
/// its missing files and of its trash, how far they played its files (<see cref="PlaybackState"/>), their
/// collections (<see cref="Collection"/>) and their own markers in videos (<see cref="VideoMarker"/>). By batches, so that an account with many rows never holds the tables in one
/// long statement.
/// </summary>
public sealed class FavouriteCleanup(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>Rows deleted per statement.</summary>
    public const int BatchSize = 1000;

    /// <summary>
    /// The accounts with favourites or playback anywhere in the index (each table read through its index on the
    /// account).
    /// </summary>
    public async Task<IReadOnlySet<int>> AccountsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var accounts = new HashSet<int>();
        accounts.UnionWith(await db.FileMarks.Select(m => m.UserId).Distinct().ToListAsync(cancellationToken));
        accounts.UnionWith(
            await db.MissingFileFavourites.Select(f => f.UserId).Distinct().ToListAsync(cancellationToken)
        );
        accounts.UnionWith(await db.TrashFavourites.Select(f => f.UserId).Distinct().ToListAsync(cancellationToken));
        accounts.UnionWith(await db.PlaybackStates.Select(p => p.UserId).Distinct().ToListAsync(cancellationToken));
        accounts.UnionWith(await db.Collections.Select(c => c.OwnerId).Distinct().ToListAsync(cancellationToken));
        accounts.UnionWith(
            await db
                .VideoMarkers.Where(m => m.UserId != null)
                .Select(m => m.UserId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken)
        );
        return accounts;
    }

    /// <summary>Removes every favourite and playback row of the account <paramref name="userId"/>.</summary>
    /// <returns>Rows removed.</returns>
    public async Task<int> RemoveAccountAsync(int userId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var removed = 0;
        while (true)
        {
            var fileIds = await db
                .FileMarks.Where(m => m.UserId == userId)
                .OrderBy(m => m.FileId)
                .Select(m => m.FileId)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (fileIds.Count == 0)
                break;
            removed += await db
                .FileMarks.Where(m => m.UserId == userId && fileIds.Contains(m.FileId))
                .ExecuteDeleteAsync(cancellationToken);
        }
        removed += await RemovePlaybackAsync(db, userId, cancellationToken);
        removed += await RemoveCollectionsAsync(db, userId, cancellationToken);
        removed += await db.VideoMarkers.Where(m => m.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return removed + await RemoveKeptAsync(db, userId, cancellationToken);
    }

    /// <summary>How far the account played the library's files, forgotten.</summary>
    private static async Task<int> RemovePlaybackAsync(SfeDbContext db, int userId, CancellationToken cancellationToken)
    {
        var removed = 0;
        while (true)
        {
            var fileIds = await db
                .PlaybackStates.Where(p => p.UserId == userId)
                .OrderBy(p => p.FileId)
                .Select(p => p.FileId)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (fileIds.Count == 0)
                return removed;
            removed += await db
                .PlaybackStates.Where(p => p.UserId == userId && fileIds.Contains(p.FileId))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }

    /// <summary>
    /// The account's collections, deleted one at a time (each takes its items with it): nobody else can change them.
    /// </summary>
    private static async Task<int> RemoveCollectionsAsync(
        SfeDbContext db,
        int userId,
        CancellationToken cancellationToken
    )
    {
        var ids = await db.Collections.Where(c => c.OwnerId == userId).Select(c => c.Id).ToListAsync(cancellationToken);
        var removed = 0;
        foreach (var id in ids)
            removed += await db.Collections.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken);
        return removed;
    }

    /// <summary>The account's favourites kept for missing files and in the trash, removed.</summary>
    private static async Task<int> RemoveKeptAsync(SfeDbContext db, int userId, CancellationToken cancellationToken)
    {
        var removed = 0;
        while (true)
        {
            var missingIds = await db
                .MissingFileFavourites.Where(f => f.UserId == userId)
                .OrderBy(f => f.MissingFileId)
                .Select(f => f.MissingFileId)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (missingIds.Count == 0)
                break;
            removed += await db
                .MissingFileFavourites.Where(f => f.UserId == userId && missingIds.Contains(f.MissingFileId))
                .ExecuteDeleteAsync(cancellationToken);
        }
        while (true)
        {
            var ids = await db
                .TrashFavourites.Where(f => f.UserId == userId)
                .OrderBy(f => f.Id)
                .Select(f => f.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (ids.Count == 0)
                return removed;
            removed += await db.TrashFavourites.Where(f => ids.Contains(f.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }
}
