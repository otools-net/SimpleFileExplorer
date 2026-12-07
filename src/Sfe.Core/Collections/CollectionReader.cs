using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// A collection's items as a reader sees them: only the files the folder rules let the reader see (the same SQL filter
/// as searches and the Continue list), in the collection's order, page by page from a cursor (position, then file id).
/// What the reader can't see is neither listed nor counted.
/// </summary>
public sealed class CollectionReader(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    FileSearchService search
)
{
    /// <summary>
    /// The page after <paramref name="after"/> (null: the first) of up to <paramref name="limit"/> items; null when the
    /// cursor isn't one.
    /// </summary>
    public async Task<CollectionItemPage?> PageAsync(
        int collectionId,
        PathFilter? visible,
        string? after,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        (long Position, int FileId)? cursor = null;
        if (after is not null && (cursor = ParseCursor(after)) is null)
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
                i.FileId,
                i.Position,
                i.File!.FullName,
            })
            .Take(limit + 1)
            .ToListAsync(cancellationToken);
        var shown = rows.Take(limit).ToList();
        var ids = shown.Select(r => r.FileId).ToList();
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var files = db.Files.AsNoTracking().Where(f => ids.Contains(f.Id)).OrderBy(f => f.Id);
        var byPath = (await search.ItemsAsync(files, ids.Count, graph, cancellationToken)).ToDictionary(
            item => item.Path,
            LibraryPaths.PathComparer
        );
        var ordered = shown
            .Select(r => paths.ToRelative(r.FullName) is { } path ? byPath.GetValueOrDefault(path) : null)
            .OfType<LibraryItem>()
            .ToList();
        var next = rows.Count > limit ? Cursor(shown[^1].Position, shown[^1].FileId) : null;
        return new CollectionItemPage(ordered, next);
    }

    /// <summary>
    /// How many of the collection's files the reader sees (at most <see cref="CollectionLimits.MaxItems"/>).
    /// </summary>
    public async Task<int> CountAsync(
        int collectionId,
        PathFilter? visible,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Visible(db, collectionId, visible).CountAsync(cancellationToken);
    }

    /// <summary>
    /// The full path of the file shown for the collection: its cover when the reader sees it and it is still one of
    /// its files, else its first file the reader sees; null for none.
    /// </summary>
    public async Task<string?> CoverAsync(
        CollectionInfo collection,
        PathFilter? visible,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = Visible(db, collection.Id, visible);
        var chosen = collection.CoverFileId is { } cover ? items.Where(i => i.FileId == cover) : items;
        var first = await chosen
            .OrderBy(i => i.Position)
            .ThenBy(i => i.FileId)
            .Select(i => i.File!.FullName)
            .FirstOrDefaultAsync(cancellationToken);
        if (first is not null || collection.CoverFileId is null)
            return first;
        // The cover chosen is hidden from the reader, or gone: the first file the reader sees instead.
        return await items
            .OrderBy(i => i.Position)
            .ThenBy(i => i.FileId)
            .Select(i => i.File!.FullName)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// The full paths of the covers chosen for <paramref name="collections"/> that the reader sees, by collection (one
    /// query); a collection with none chosen, or one the reader doesn't see, is left out.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, string>> ChosenCoversAsync(
        IReadOnlyCollection<CollectionInfo> collections,
        PathFilter? visible,
        CancellationToken cancellationToken = default
    )
    {
        var covers = collections
            .Where(c => c.CoverFileId is not null)
            .ToDictionary(c => c.Id, c => c.CoverFileId!.Value);
        if (covers.Count == 0)
            return new Dictionary<int, string>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var collectionIds = covers.Keys.ToList();
        var fileIds = covers.Values.Distinct().ToList();
        var files = db.Files.AsNoTracking().WhereVisible(db, visible, f => f.FullName, paths);
        var rows = await (
            from item in db.CollectionItems
            where collectionIds.Contains(item.CollectionId) && fileIds.Contains(item.FileId)
            join file in files on item.FileId equals file.Id
            select new
            {
                item.CollectionId,
                item.FileId,
                file.FullName,
            }
        ).ToListAsync(cancellationToken);
        return rows.Where(r => covers[r.CollectionId] == r.FileId).ToDictionary(r => r.CollectionId, r => r.FullName);
    }

    /// <summary>The collection's items whose file the reader sees.</summary>
    private IQueryable<CollectionItem> Visible(SfeDbContext db, int collectionId, PathFilter? visible)
    {
        var files = db.Files.AsNoTracking().WhereVisible(db, visible, f => f.FullName, paths);
        return db.CollectionItems.Where(i => i.CollectionId == collectionId && files.Any(f => f.Id == i.FileId));
    }

    private static string Cursor(long position, int fileId) =>
        string.Create(CultureInfo.InvariantCulture, $"{position}:{fileId}");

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
