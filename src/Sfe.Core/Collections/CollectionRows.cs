using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// Puts a file back into the collections another index row of it was in: a relinked missing file, the copy kept of a
/// duplicate. Written within the caller's transaction, if any.
/// </summary>
internal static class CollectionRows
{
    /// <summary>
    /// Adds <paramref name="fileId"/> to each collection of <paramref name="places"/> (collection, position) that
    /// doesn't hold it yet, at that position; a collection full by now is left as it is.
    /// </summary>
    public static async Task GiveAsync(
        SfeDbContext db,
        int fileId,
        IReadOnlyCollection<(int CollectionId, long Position)> places,
        CancellationToken cancellationToken
    )
    {
        if (places.Count == 0)
            return;
        var collectionIds = places.Select(p => p.CollectionId).Distinct().ToList();
        var holding = (
            await db
                .CollectionItems.Where(i => i.FileId == fileId && collectionIds.Contains(i.CollectionId))
                .Select(i => i.CollectionId)
                .ToListAsync(cancellationToken)
        ).ToHashSet();
        var full = (
            await db
                .CollectionItems.Where(i => collectionIds.Contains(i.CollectionId))
                .GroupBy(i => i.CollectionId)
                .Where(g => g.Count() >= CollectionLimits.MaxItems)
                .Select(g => g.Key)
                .ToListAsync(cancellationToken)
        ).ToHashSet();
        foreach (var (collectionId, position) in places.DistinctBy(p => p.CollectionId))
        {
            if (holding.Contains(collectionId) || full.Contains(collectionId))
                continue;
            db.CollectionItems.Add(
                new CollectionItem
                {
                    CollectionId = collectionId,
                    FileId = fileId,
                    Position = position,
                }
            );
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
