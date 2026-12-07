using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// Adds files to a collection, takes them out and changes their order (<see cref="CollectionPositions"/>). Each change
/// reads the collection's positions once (at most <see cref="CollectionLimits.MaxItems"/> rows) and writes those that
/// change, in one transaction.
/// </summary>
public sealed class CollectionItemWriter(IDbContextFactory<SfeDbContext> dbFactory, Marking.MarkTargets targets)
{
    /// <summary>
    /// The index ids of files of the library to put into a collection, in their order, indexing those not indexed yet
    /// (their folder only); else why they can't be, by field.
    /// </summary>
    public async Task<(List<int>? FileIds, IReadOnlyDictionary<string, string[]>? Errors)> IndexAsync(
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default
    )
    {
        var (files, errors) = await targets.IndexAsync(paths, cancellationToken, "So it can't go into a collection.");
        return files is null ? (null, errors) : ([.. files.Select(f => f.Id)], null);
    }

    /// <summary>
    /// The index ids of the files at <paramref name="fullPaths"/> that are indexed, by full path (one query; at most
    /// <see cref="CollectionLimits.MaxFilesPerChange"/> paths).
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> FileIdsAsync(
        IReadOnlyCollection<string> fullPaths,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var names = fullPaths.Distinct(LibraryPaths.PathComparer).ToList();
        var rows = await db
            .Files.Where(f => names.Contains(f.FullName))
            .Select(f => new { f.FullName, f.Id })
            .ToListAsync(cancellationToken);
        var ids = new Dictionary<string, int>(LibraryPaths.PathComparer);
        foreach (var row in rows)
            ids.TryAdd(row.FullName, row.Id);
        return ids;
    }

    /// <summary>
    /// Adds <paramref name="fileIds"/>, in that order, before the file <paramref name="before"/> (null or not in it:
    /// at the end); those already in the collection stay where they are.
    /// </summary>
    public Task<CollectionAddition> AddAsync(
        int collectionId,
        IReadOnlyList<int> fileIds,
        int? before = null,
        CancellationToken cancellationToken = default
    ) =>
        ChangeAsync(
            collectionId,
            async (db, current) =>
            {
                var there = current.Select(item => item.FileId).ToHashSet();
                var block = fileIds.Distinct().Where(id => !there.Contains(id)).ToList();
                if (block.Count == 0)
                    return new CollectionAddition(CollectionChange.Done);
                if (current.Count + block.Count > CollectionLimits.MaxItems)
                    return new CollectionAddition(CollectionChange.Full);
                var positions = CollectionPositions.Place(current, block, before);
                await WriteAsync(db, collectionId, positions, block, cancellationToken);
                return new CollectionAddition(CollectionChange.Done, block.Count);
            },
            cancellationToken
        );

    /// <summary>
    /// Moves <paramref name="fileIds"/> (those in the collection, keeping their order) before the file
    /// <paramref name="before"/> (null: to the end).
    /// </summary>
    public async Task<CollectionChange> MoveAsync(
        int collectionId,
        IReadOnlyCollection<int> fileIds,
        int? before,
        CancellationToken cancellationToken = default
    ) =>
        (
            await ChangeAsync(
                collectionId,
                async (db, current) =>
                {
                    var moving = fileIds.ToHashSet();
                    var block = current
                        .Where(item => moving.Contains(item.FileId))
                        .Select(item => item.FileId)
                        .ToList();
                    if (block.Count > 0)
                    {
                        var positions = CollectionPositions.Place(current, block, before);
                        await WriteAsync(db, collectionId, positions, [], cancellationToken);
                    }
                    return new CollectionAddition(CollectionChange.Done);
                },
                cancellationToken
            )
        ).Status;

    /// <summary>
    /// Takes <paramref name="fileIds"/> out of the collection (the files stay); the cover too if it was one.
    /// </summary>
    /// <returns>The files taken out; null when the collection isn't there.</returns>
    public async Task<int?> RemoveAsync(
        int collectionId,
        IReadOnlyCollection<int> fileIds,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = fileIds.ToList();
        var removed = await db
            .CollectionItems.Where(i => i.CollectionId == collectionId && ids.Contains(i.FileId))
            .ExecuteDeleteAsync(cancellationToken);
        var found = await db
            .Collections.Where(c => c.Id == collectionId)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(
                            c => c.CoverFileId,
                            c => c.CoverFileId != null && ids.Contains(c.CoverFileId.Value) ? null : c.CoverFileId
                        )
                        .SetProperty(c => c.UpdatedAt, DateTime.UtcNow),
                cancellationToken
            );
        return found == 0 ? null : removed;
    }

    /// <summary>
    /// Runs <paramref name="change"/> on the collection's items in order (file id, position), in a transaction; a
    /// second try when another request added one of the files meanwhile.
    /// </summary>
    private async Task<CollectionAddition> ChangeAsync(
        int collectionId,
        Func<SfeDbContext, List<(int FileId, long Position)>, Task<CollectionAddition>> change,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                return await db
                    .Database.CreateExecutionStrategy()
                    .ExecuteAsync(async () =>
                    {
                        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                        if (!await db.Collections.AnyAsync(c => c.Id == collectionId, cancellationToken))
                            return new CollectionAddition(CollectionChange.NotFound);
                        var current = (
                            await db
                                .CollectionItems.Where(i => i.CollectionId == collectionId)
                                .OrderBy(i => i.Position)
                                .ThenBy(i => i.FileId)
                                .Select(i => new { i.FileId, i.Position })
                                .ToListAsync(cancellationToken)
                        )
                            .Select(i => (i.FileId, i.Position))
                            .ToList();
                        var result = await change(db, current);
                        await transaction.CommitAsync(cancellationToken);
                        return result;
                    });
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another request added one of these files at the same time: read the items again.
            }
        }
    }

    /// <summary>Writes the new positions: the rows of <paramref name="added"/> are new, the others exist.</summary>
    private static async Task WriteAsync(
        SfeDbContext db,
        int collectionId,
        Dictionary<int, long> positions,
        IReadOnlyCollection<int> added,
        CancellationToken cancellationToken
    )
    {
        var adding = added.ToHashSet();
        foreach (var (fileId, position) in positions)
        {
            var item = new CollectionItem
            {
                CollectionId = collectionId,
                FileId = fileId,
                Position = position,
            };
            if (adding.Contains(fileId))
                db.CollectionItems.Add(item);
            else
                db.CollectionItems.Attach(item).Property(i => i.Position).IsModified = true;
        }
        await db.SaveChangesAsync(cancellationToken);
        await db
            .Collections.Where(c => c.Id == collectionId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }
}
