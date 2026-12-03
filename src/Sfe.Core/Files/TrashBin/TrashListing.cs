using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The trash as its page shows it: entries newest first, filtered by what the asker may see, their count for the
/// sidebar and the space they take.
/// </summary>
public sealed class TrashListing(IDbContextFactory<SfeDbContext> dbFactory, TrashPurge purge)
{
    /// <summary>Newest first, the entries <paramref name="visible"/> lets through.</summary>
    /// <param name="before">The <see cref="TrashPage.Next"/> of the previous page.</param>
    /// <param name="limit">Entries on the page; 50 when null, at most <see cref="Trash.MaxPageSize"/>.</param>
    /// <param name="visible">Whether the asker may see an entry.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public async Task<TrashPage> ListAsync(
        int? before,
        int? limit,
        Func<TrashItem, bool> visible,
        CancellationToken cancellationToken = default
    )
    {
        purge.PurgeWhenDue();
        var size = Math.Clamp(limit ?? 50, 1, Trash.MaxPageSize);
        var items = new List<TrashItem>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var cursor = before ?? int.MaxValue;
        var more = false;
        // What the person may see is decided per entry: read on until the page is full.
        while (items.Count <= size)
        {
            var batch = await db
                .TrashEntries.AsNoTracking()
                .Where(t => t.Id < cursor)
                .OrderByDescending(t => t.Id)
                .Take(size * 2)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                break;
            cursor = batch[^1].Id;
            items.AddRange(batch.Select(ToItem).Where(visible));
            if (batch.Count < size * 2)
                break;
        }
        if (items.Count > size)
        {
            more = true;
            items.RemoveRange(size, items.Count - size);
        }
        return new TrashPage(items, more, more ? items[^1].Id : null, purge.RetentionDays);
    }

    /// <summary>
    /// How many entries <paramref name="visible"/> lets through, up to <see cref="Trash.CountCap"/>: read newest first
    /// in batches, as the pages, and never further than one past the cap.
    /// </summary>
    public async Task<TrashCount> CountAsync(
        Func<TrashItem, bool> visible,
        CancellationToken cancellationToken = default
    )
    {
        const int BatchSize = Trash.MaxPageSize;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var cursor = int.MaxValue;
        var count = 0;
        while (count <= Trash.CountCap)
        {
            var batch = await db
                .TrashEntries.AsNoTracking()
                .Where(t => t.Id < cursor)
                .OrderByDescending(t => t.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
                break;
            cursor = batch[^1].Id;
            count += batch.Select(ToItem).Count(visible);
            if (batch.Count < BatchSize)
                break;
        }
        return new TrashCount(Math.Min(count, Trash.CountCap), count > Trash.CountCap);
    }

    /// <summary>What every entry holds, added up by the database: two queries, whatever the trash's length.</summary>
    public async Task<TrashSize> SizeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var bytes = await db.TrashEntries.SumAsync(t => t.Size ?? 0, cancellationToken);
        var unknown = await db.TrashEntries.CountAsync(t => t.Size == null, cancellationToken);
        return new TrashSize(bytes, unknown);
    }

    /// <summary>The entry <paramref name="id"/>; null when it is no longer in the trash.</summary>
    public async Task<TrashItem?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => ToItem(t))
            .FirstOrDefaultAsync(cancellationToken);
    }

    internal static TrashItem ToItem(TrashEntry entry) =>
        new(
            entry.Id,
            entry.Path,
            entry.Name,
            entry.IsFolder,
            entry.Size,
            entry.Files,
            new DateTimeOffset(DateTime.SpecifyKind(entry.DeletedAt, DateTimeKind.Utc)),
            entry.DeletedBy,
            entry.DeletedById,
            entry.Rules is not null,
            entry.Kind == TrashEntryKind.PreviousVersion
        );
}
