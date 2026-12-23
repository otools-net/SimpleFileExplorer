using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// A collection's files by id and full path, for a public link to the collection (agents/docs/features/collections.md,
/// A3.3): only those the folder rules let the link's owner see (the same SQL filter as <see cref="CollectionReader"/>),
/// in the collection's order, a page at a time, one by its id, or all of them for a zip (at most
/// <see cref="CollectionLimits.MaxItems"/>). The routes check each file again on the disk.
/// </summary>
public sealed class CollectionFiles(IDbContextFactory<SfeDbContext> dbFactory, LibraryPaths paths)
{
    /// <summary>
    /// The page after <paramref name="after"/> (null: the first) of up to <paramref name="limit"/> files; null when the
    /// cursor isn't one.
    /// </summary>
    public async Task<CollectionFilePage?> PageAsync(
        int collectionId,
        PathFilter? visible,
        string? after,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        (long Position, int FileId)? cursor = null;
        if (!string.IsNullOrEmpty(after) && (cursor = ParseCursor(after)) is null)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = Visible(db, collectionId, visible);
        if (cursor is var (position, fileId))
            items = items.Where(i => i.Position > position || (i.Position == position && i.FileId > fileId));
        var rows = await items
            .OrderBy(i => i.Position)
            .ThenBy(i => i.FileId)
            .Select(i => new
            {
                i.Position,
                i.FileId,
                i.File!.FullName,
            })
            .Take(limit + 1)
            .ToListAsync(cancellationToken);
        var shown = rows.Take(limit).ToList();
        var next =
            rows.Count > limit
                ? string.Create(CultureInfo.InvariantCulture, $"{shown[^1].Position}:{shown[^1].FileId}")
                : null;
        return new CollectionFilePage([.. shown.Select(r => new CollectionFile(r.FileId, r.FullName))], next);
    }

    /// <summary>
    /// The full path of the collection's file <paramref name="fileId"/>; null when it isn't one it gives.
    /// </summary>
    public async Task<string?> FullPathAsync(
        int collectionId,
        int fileId,
        PathFilter? visible,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Visible(db, collectionId, visible)
            .Where(i => i.FileId == fileId)
            .Select(i => i.File!.FullName)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Every file of the collection, in its order (at most <see cref="CollectionLimits.MaxItems"/>).</summary>
    public async Task<IReadOnlyList<CollectionFile>> AllAsync(
        int collectionId,
        PathFilter? visible,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Visible(db, collectionId, visible)
            .OrderBy(i => i.Position)
            .ThenBy(i => i.FileId)
            .Select(i => new CollectionFile(i.FileId, i.File!.FullName))
            .Take(CollectionLimits.MaxItems)
            .ToListAsync(cancellationToken);
    }

    /// <summary>The collection's items whose file the reader sees.</summary>
    private IQueryable<CollectionItem> Visible(SfeDbContext db, int collectionId, PathFilter? visible)
    {
        var files = db.Files.AsNoTracking().WhereVisible(db, visible, f => f.FullName, paths);
        return db.CollectionItems.Where(i => i.CollectionId == collectionId && files.Any(f => f.Id == i.FileId));
    }

    private static (long, int)? ParseCursor(string after)
    {
        var parts = after.Split(':');
        return
            parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var position)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var fileId)
            ? (position, fileId)
            : null;
    }
}
