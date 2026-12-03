using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The index side of the trash: what is deleted is measured from its index rows, the tags of its files kept in its
/// entry and its rows forgotten (not as missing files); a restored entry's files are indexed and get their tags back.
/// </summary>
public sealed class TrashIndex(IDbContextFactory<SfeDbContext> dbFactory, DirectoryIndexer indexer)
{
    /// <summary>
    /// The size and the count of files of what is at <paramref name="full"/>, as the index knows them.
    /// </summary>
    internal async Task<(long? Size, int? Files)> MeasureAsync(
        string full,
        bool isFolder,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var indexed = db.Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full));
        var files = await indexed.CountAsync(cancellationToken);
        if (!isFolder)
            return (new FileInfo(full).Length, null);
        if (files == 0 && !await db.Directories.AnyAsync(d => d.FullName == full, cancellationToken))
            return (null, null);
        return (await indexed.SumAsync(f => (long?)f.Size, cancellationToken) ?? 0, files);
    }

    /// <summary>
    /// The indexed files at or below <paramref name="full"/> (for a folder); the file itself otherwise.
    /// </summary>
    internal async Task<List<string>> FilesOfAsync(string full, bool isFolder, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return isFolder
            ? await db
                .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
                .Select(f => f.FullName)
                .ToListAsync(cancellationToken)
            : [full];
    }

    /// <summary>
    /// The tags of the files at or below <paramref name="full"/> go into the entry; their index rows go away (not as
    /// missing files).
    /// </summary>
    internal async Task KeepTagsAndForgetRowsAsync(int entryId, string full, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // From the links (a join): SQLite can't run the APPLY a SelectMany over the files makes.
            var tagged = await db
                .FileTags.AsNoTracking()
                .Where(SearchPredicateBuilder.InTree<FileTag>(db, l => l.File!.FullName, full))
                .Select(l => new { l.File!.FullName, l.TagId })
                .ToListAsync(cancellationToken);
            foreach (var link in tagged)
            {
                db.TrashTags.Add(
                    new TrashTag
                    {
                        TrashEntryId = entryId,
                        Path =
                            link.FullName.Length <= full.Length
                                ? string.Empty
                                : link.FullName[(full.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/'),
                        TagId = link.TagId,
                    }
                );
            }
            await db.SaveChangesAsync(cancellationToken);
            await ForgetRowsAsync(db, full, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
        });
    }

    /// <summary>The index rows of what is at <paramref name="full"/> forgotten, to the last.</summary>
    internal async Task ForgetRowsAsync(string full)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await ForgetRowsAsync(db, full, CancellationToken.None);
    }

    /// <summary>
    /// The tagged files of a restored entry are indexed at once and get their tags back; a file restored is indexed
    /// at once (one file), a folder by the scan after the restore.
    /// </summary>
    internal async Task IndexAndGiveTagsBackAsync(TrashEntry entry, string target)
    {
        if (!entry.IsFolder)
            await indexer.IndexFilesAsync([target], CancellationToken.None);
        await GiveTagsBackAsync(entry, target, CancellationToken.None);
    }

    private static async Task ForgetRowsAsync(SfeDbContext db, string full, CancellationToken cancellationToken)
    {
        // A folder's files go with it (cascade); a file alone by its own row.
        await db
            .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, full))
            .ExecuteDeleteAsync(cancellationToken);
        await db.Files.Where(f => f.FullName == full).ExecuteDeleteAsync(cancellationToken);
    }

    private async Task GiveTagsBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        if (entry.Tags.Count == 0)
            return;
        var byFile = entry
            .Tags.GroupBy(
                t =>
                    t.Path.Length == 0
                        ? target
                        : Path.Combine(target, t.Path.Replace('/', Path.DirectorySeparatorChar)),
                LibraryPaths.PathComparer
            )
            .ToDictionary(g => g.Key, g => g.Select(t => t.TagId).Distinct().ToList(), LibraryPaths.PathComparer);
        var ids = await indexer.IndexFilesAsync([.. byFile.Keys], cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var known = (await db.Tags.Select(t => t.Id).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var (file, tagIds) in byFile)
        {
            if (!ids.TryGetValue(file, out var fileId))
                continue;
            var existing = await db
                .FileTags.Where(l => l.FileId == fileId)
                .Select(l => l.TagId)
                .ToListAsync(cancellationToken);
            foreach (var tagId in tagIds.Where(known.Contains).Except(existing))
                db.FileTags.Add(new FileTag { FileId = fileId, TagId = tagId });
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
