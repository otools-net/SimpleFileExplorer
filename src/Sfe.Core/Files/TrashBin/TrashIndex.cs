using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The index side of the trash: what is deleted is measured from its index rows, the tags, ratings, favourites and
/// descriptions of its files kept in its entry and its rows forgotten (not as missing files); a restored entry's files
/// are indexed and get them back.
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
    /// The tags, ratings and favourites of the files at or below <paramref name="full"/> go into the entry; their index
    /// rows go away (not as missing files).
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
                        Path = Inside(full, link.FullName),
                        TagId = link.TagId,
                    }
                );
            }

            await db.SaveChangesAsync(cancellationToken);
            await KeepRatingsAsync(db, entryId, full, cancellationToken);
            await KeepFavouritesAsync(db, entryId, full, cancellationToken);
            await KeepNotesAsync(db, entryId, full, cancellationToken);
            await ForgetRowsAsync(db, full, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
        });
    }

    /// <summary>
    /// The ratings of the files at or below <paramref name="full"/>, as JSON by path inside the trashed item, into the
    /// entry (<see cref="TrashEntry.Ratings"/>).
    /// </summary>
    private static async Task KeepRatingsAsync(
        SfeDbContext db,
        int entryId,
        string full,
        CancellationToken cancellationToken
    )
    {
        var rated = await db
            .Files.AsNoTracking()
            .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
            .Where(f => f.Rating != null)
            .Select(f => new { f.FullName, f.Rating })
            .ToListAsync(cancellationToken);
        if (rated.Count == 0)
            return;
        var ratings = JsonSerializer.Serialize(rated.ToDictionary(r => Inside(full, r.FullName), r => r.Rating!.Value));
        await db
            .TrashEntries.Where(e => e.Id == entryId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Ratings, ratings), cancellationToken);
    }

    /// <summary>
    /// The accounts that have files at or below <paramref name="full"/> among their favourites, into the entry
    /// (<see cref="TrashFavourite"/>).
    /// </summary>
    private static async Task KeepFavouritesAsync(
        SfeDbContext db,
        int entryId,
        string full,
        CancellationToken cancellationToken
    )
    {
        var favourites = await db
            .FileMarks.AsNoTracking()
            .Where(SearchPredicateBuilder.InTree<FileMark>(db, m => m.File!.FullName, full))
            .Select(m => new { m.File!.FullName, m.UserId })
            .ToListAsync(cancellationToken);
        foreach (var favourite in favourites)
        {
            db.TrashFavourites.Add(
                new TrashFavourite
                {
                    TrashEntryId = entryId,
                    Path = Inside(full, favourite.FullName),
                    UserId = favourite.UserId,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The descriptions of the files at or below <paramref name="full"/>, into the entry (<see cref="TrashNote"/>).
    /// </summary>
    private static async Task KeepNotesAsync(
        SfeDbContext db,
        int entryId,
        string full,
        CancellationToken cancellationToken
    )
    {
        var notes = await db
            .FileNotes.AsNoTracking()
            .Where(SearchPredicateBuilder.InTree<FileNote>(db, n => n.File!.FullName, full))
            .Select(n => new
            {
                n.File!.FullName,
                n.Text,
                n.AuthorId,
                n.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        foreach (var note in notes)
        {
            db.TrashNotes.Add(
                new TrashNote
                {
                    TrashEntryId = entryId,
                    Path = Inside(full, note.FullName),
                    Text = note.Text,
                    AuthorId = note.AuthorId,
                    UpdatedAt = note.UpdatedAt,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The path of <paramref name="file"/> inside the trashed item <paramref name="full"/> ('/' separated).
    /// </summary>
    private static string Inside(string full, string file) =>
        file.Length <= full.Length ? string.Empty : file[(full.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>The index rows of what is at <paramref name="full"/> forgotten, to the last.</summary>
    internal async Task ForgetRowsAsync(string full)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await ForgetRowsAsync(db, full, CancellationToken.None);
    }

    /// <summary>
    /// The files of a restored entry with tags, ratings or favourites are indexed at once and get them back; a file
    /// restored is indexed at once (one file), a folder by the scan after the restore.
    /// </summary>
    internal async Task IndexAndGiveTagsBackAsync(TrashEntry entry, string target)
    {
        if (!entry.IsFolder)
            await indexer.IndexFilesAsync([target], CancellationToken.None);
        await GiveTagsBackAsync(entry, target, CancellationToken.None);
        await GiveRatingsBackAsync(entry, target, CancellationToken.None);
        await GiveFavouritesBackAsync(entry, target, CancellationToken.None);
        await GiveNotesBackAsync(entry, target, CancellationToken.None);
    }

    private static async Task ForgetRowsAsync(SfeDbContext db, string full, CancellationToken cancellationToken)
    {
        // A folder's files go with it (cascade); a file alone by its own row.
        await db
            .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, full))
            .ExecuteDeleteAsync(cancellationToken);
        await db.Files.Where(f => f.FullName == full).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>The ratings kept in the entry, given back to the restored files that have none meanwhile.</summary>
    private async Task GiveRatingsBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        if (entry.Ratings is null || JsonSerializer.Deserialize<Dictionary<string, int>>(entry.Ratings) is not { } kept)
            return;
        var byFile = kept.ToDictionary(r => At(target, r.Key), r => r.Value, LibraryPaths.PathComparer);
        var ids = await indexer.IndexFilesAsync([.. byFile.Keys], cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var group in byFile.Where(r => ids.ContainsKey(r.Key)).GroupBy(r => r.Value))
        {
            var rating = group.Key;
            var fileIds = group.Select(r => ids[r.Key]).ToList();
            await db
                .Files.Where(f => fileIds.Contains(f.Id) && f.Rating == null)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, rating), cancellationToken);
        }
    }

    /// <summary>The favourites kept in the entry, given back to the accounts that still lack them.</summary>
    private async Task GiveFavouritesBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var kept = await db
            .TrashFavourites.Where(f => f.TrashEntryId == entry.Id)
            .Select(f => new { f.Path, f.UserId })
            .ToListAsync(cancellationToken);
        if (kept.Count == 0)
            return;
        var byFile = kept.GroupBy(f => At(target, f.Path), LibraryPaths.PathComparer)
            .ToDictionary(g => g.Key, g => g.Select(f => f.UserId).ToList(), LibraryPaths.PathComparer);
        var ids = await indexer.IndexFilesAsync([.. byFile.Keys], cancellationToken);
        foreach (var (file, userIds) in byFile)
        {
            if (ids.TryGetValue(file, out var fileId))
                await FavouriteRows.GiveAsync(db, fileId, userIds, cancellationToken);
        }
    }

    /// <summary>
    /// The descriptions kept in the entry, given back to the restored files that have none meanwhile.
    /// </summary>
    private async Task GiveNotesBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var kept = await db
            .TrashNotes.Where(n => n.TrashEntryId == entry.Id)
            .Select(n => new { n.Path, Note = new FileNoteRecord(n.Text, n.AuthorId, n.UpdatedAt) })
            .ToListAsync(cancellationToken);
        if (kept.Count == 0)
            return;
        var byFile = kept.ToDictionary(n => At(target, n.Path), n => n.Note, LibraryPaths.PathComparer);
        var ids = await indexer.IndexFilesAsync([.. byFile.Keys], cancellationToken);
        foreach (var (file, note) in byFile)
        {
            if (ids.TryGetValue(file, out var fileId))
                await FileNoteRows.GiveAsync(db, fileId, note, cancellationToken);
        }
    }

    /// <summary>The full path of the file at <paramref name="inside"/> in the restored item.</summary>
    private static string At(string target, string inside) =>
        inside.Length == 0 ? target : Path.Combine(target, inside.Replace('/', Path.DirectorySeparatorChar));

    private async Task GiveTagsBackAsync(TrashEntry entry, string target, CancellationToken cancellationToken)
    {
        if (entry.Tags.Count == 0)
            return;
        var byFile = entry
            .Tags.GroupBy(t => At(target, t.Path), LibraryPaths.PathComparer)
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
