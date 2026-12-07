using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// The collections of a space (agents/docs/features/collections.md): made, renamed, shared, given a cover and deleted
/// by their owner. Their items: <see cref="CollectionItemWriter"/> and <see cref="CollectionReader"/>.
/// </summary>
public sealed class CollectionStore(IDbContextFactory<SfeDbContext> dbFactory)
{
    /// <summary>
    /// The collections <paramref name="userId"/> sees (null: a visitor, who sees the shared ones): its own first, then
    /// those the others share, each by name; at most <see cref="CollectionLimits.MaxListed"/>.
    /// </summary>
    public async Task<IReadOnlyList<CollectionInfo>> ListAsync(
        int? userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var own = userId is { } owner
            ? await Infos(ByName(db.Collections.Where(c => c.OwnerId == owner)).Take(CollectionLimits.MaxPerAccount))
                .ToListAsync(cancellationToken)
            : [];
        var others = ByName(db.Collections.Where(c => c.Shared && c.OwnerId != userId));
        var shared = await Infos(others.Take(CollectionLimits.MaxListed - own.Count)).ToListAsync(cancellationToken);
        return [.. own, .. shared];
    }

    /// <summary>The collection <paramref name="id"/>; null when there is none.</summary>
    public async Task<CollectionInfo?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Infos(db.Collections.Where(c => c.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>The names of the collections of <paramref name="ids"/> that are there, by id (one query).</summary>
    public async Task<IReadOnlyDictionary<int, string>> NamesAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default
    )
    {
        if (ids.Count == 0)
            return new Dictionary<int, string>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Collections.Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }

    /// <summary>
    /// Makes an empty collection; null when the account has <see cref="CollectionLimits.MaxPerAccount"/> already.
    /// </summary>
    public async Task<CollectionInfo?> CreateAsync(
        int ownerId,
        string name,
        bool shared,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var owned = await db.Collections.CountAsync(c => c.OwnerId == ownerId, cancellationToken);
        if (owned >= CollectionLimits.MaxPerAccount)
            return null;
        var now = DateTime.UtcNow;
        var collection = new Collection
        {
            Name = name,
            OwnerId = ownerId,
            Shared = shared,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Collections.Add(collection);
        await db.SaveChangesAsync(cancellationToken);
        return Info(collection);
    }

    /// <summary>Renames the collection and shares it or not; null leaves that part as it is.</summary>
    public async Task<CollectionInfo?> UpdateAsync(
        int id,
        string? name,
        bool? shared,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Collections.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) is not { } collection)
            return null;
        collection.Name = name ?? collection.Name;
        collection.Shared = shared ?? collection.Shared;
        collection.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Info(collection);
    }

    /// <summary>
    /// Shows <paramref name="fileId"/> for the collection (null: its first file); it must be one of its files.
    /// </summary>
    public async Task<CollectionChange> SetCoverAsync(
        int id,
        int? fileId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var isItem =
            fileId is not { } file
            || await db.CollectionItems.AnyAsync(i => i.CollectionId == id && i.FileId == file, cancellationToken);
        if (!isItem)
            return CollectionChange.NotAnItem;
        var changed = await db
            .Collections.Where(c => c.Id == id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(c => c.CoverFileId, fileId).SetProperty(c => c.UpdatedAt, DateTime.UtcNow),
                cancellationToken
            );
        return changed == 0 ? CollectionChange.NotFound : CollectionChange.Done;
    }

    /// <summary>Deletes the collection and its items (the files stay); false when there is none.</summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Collections.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) is not { } collection)
            return false;
        // Loaded and removed (not ExecuteDelete): the items and kept items go by the database's cascade.
        db.Collections.Remove(collection);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static IQueryable<Collection> ByName(IQueryable<Collection> collections) =>
        collections.OrderBy(c => c.Name).ThenBy(c => c.Id);

    private static IQueryable<CollectionInfo> Infos(IQueryable<Collection> collections) =>
        collections.Select(c => new CollectionInfo(
            c.Id,
            c.Name,
            c.OwnerId,
            c.Shared,
            c.CoverFileId,
            c.CreatedAt,
            c.UpdatedAt
        ));

    private static CollectionInfo Info(Collection c) =>
        new(c.Id, c.Name, c.OwnerId, c.Shared, c.CoverFileId, c.CreatedAt, c.UpdatedAt);
}
