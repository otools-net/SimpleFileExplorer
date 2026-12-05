using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>The index rows of a file or folder moved take its new path, keeping their ids (and tags).</summary>
public sealed class IndexRowMoves(IDbContextFactory<SfeDbContext> dbFactory, DirectoryIndexer indexer)
{
    /// <summary>Longer than any path: what <c>SUBSTRING</c> keeps of the end of a path (the rest of it).</summary>
    private const int PathRest = 32767;

    /// <summary>
    /// The index rows of <paramref name="from"/> (and below it) take the new path, in one transaction, keeping their
    /// ids: tags, fingerprints and resolutions stay. Rows left at <paramref name="to"/> by something no longer there
    /// are forgotten first (tagged files kept as missing).
    /// </summary>
    internal async Task MoveAsync(string from, string to, bool isFolder, CancellationToken cancellationToken)
    {
        // A case-only rename on Windows: the same place for the file system (and the index's collation).
        if (!LibraryPaths.PathComparer.Equals(from, to))
            await indexer.ForgetAsync(to, cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (isFolder)
                await MoveFolderRowsAsync(db, from, to, cancellationToken);
            else
                await MoveFileRowAsync(db, from, to, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    /// <summary>The index rows of <paramref name="full"/> and below it forgotten.</summary>
    internal Task ForgetAsync(string full, CancellationToken cancellationToken) =>
        indexer.ForgetAsync(full, cancellationToken);

    /// <summary>The folder's row and the rows below it take the new path; the folder its name and parent.</summary>
    private async Task MoveFolderRowsAsync(SfeDbContext db, string from, string to, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(to);
        var parent = Path.GetDirectoryName(to);
        var cut = from.Length;
        var parentId = parent is null
            ? null
            : await indexer.FolderIdAsync(db, parent, create: false, cancellationToken);
        await db
            .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(d => d.FullName, d => to + d.FullName.Substring(cut, PathRest)),
                cancellationToken
            );
        await db
            .Directories.Where(d => d.FullName == to)
            .ExecuteUpdateAsync(
                s => s.SetProperty(d => d.Name, name).SetProperty(d => d.ParentId, parentId),
                cancellationToken
            );
        await db
            .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, from))
            .ExecuteUpdateAsync(
                s => s.SetProperty(f => f.FullName, f => to + f.FullName.Substring(cut, PathRest)),
                cancellationToken
            );
    }

    /// <summary>
    /// The file's row takes the new path, name and folder (and loses its health flags, which depend on its name); a
    /// file's row needs its folder's: made when the folder has none yet (a file moved into a folder never scanned).
    /// </summary>
    private async Task MoveFileRowAsync(SfeDbContext db, string from, string to, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(to);
        var parent = Path.GetDirectoryName(to);
        var file = db.Files.Where(f => f.FullName == from);
        if (
            parent is null
            || !await file.AnyAsync(cancellationToken)
            || await indexer.FolderIdAsync(db, parent, create: true, cancellationToken) is not { } folderId
        )
        {
            // Its folder can't be indexed: the file isn't either, as after a scan.
            await file.ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        await file.ExecuteUpdateAsync(
            s =>
                s.SetProperty(f => f.FullName, to)
                    .SetProperty(f => f.Name, stem)
                    .SetProperty(f => f.Extension, extension)
                    .SetProperty(f => f.DirectoryId, folderId)
                    // Its name changed: the next scan checks it again.
                    .SetProperty(f => f.HealthFlags, (int?)null),
            cancellationToken
        );
    }
}
