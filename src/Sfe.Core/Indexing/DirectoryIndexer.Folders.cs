using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>Folders of the index removed or forgotten, and what the index holds of a folder.</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>
    /// Removes a folder, its sub-folders and (through cascade) their files from the index; files with tags, a rating,
    /// favourites, collections or a description are kept as missing files first, a whole folder moving (or its drive
    /// missing) being the case relinking matters most for.
    /// </summary>
    private async Task<int> DeleteTreeAsync(SfeDbContext db, string fullName, CancellationToken cancellationToken) =>
        await MissingFileRecorder.DeleteAsync(
            db,
            db.Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, fullName)),
            db.Directories.Where(
                SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, fullName)
            ).ExecuteDeleteAsync,
            RememberMissing,
            cancellationToken
        );

    /// <summary>Removes a folder and everything below it from the index (see <see cref="DeleteTreeAsync"/>).</summary>
    /// <returns>What the index held of the folder.</returns>
    public async Task<IndexedFolderStats> RemoveTreeAsync(
        string fullPath,
        CancellationToken cancellationToken = default
    )
    {
        var stats = await GetStatsAsync(fullPath, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await DeleteTreeAsync(db, Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath)), cancellationToken);
        return stats;
    }

    /// <summary>
    /// Forgets what the index still holds at <paramref name="fullPath"/>, a folder (with what is below it) or a file
    /// that is not on the disk any more: before a file or folder takes that name
    /// (<see cref="Files.MovedPaths.PathMoves"/>). Tagged files are kept as missing files, as by a scan.
    /// </summary>
    internal async Task ForgetAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await MissingFileRecorder.DeleteAsync(
            db,
            db.Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, path)),
            async ct =>
                await db
                    .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, path))
                    .ExecuteDeleteAsync(ct) + await db.Files.Where(f => f.FullName == path).ExecuteDeleteAsync(ct),
            RememberMissing,
            cancellationToken
        );
    }

    /// <summary>
    /// The index row of the folder <paramref name="fullPath"/>, made (with its own parent's link) when
    /// <paramref name="create"/> and missing.
    /// </summary>
    /// <returns>null when it has none (and none was made: not asked, ignored, too long a path).</returns>
    internal async Task<int?> FolderIdAsync(
        SfeDbContext db,
        string fullPath,
        bool create,
        CancellationToken cancellationToken = default
    )
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
        var id = await db
            .Directories.Where(d => d.FullName == path)
            .Select(d => (int?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var folder = new DirectoryInfo(path);
        if (
            id is not null
            || !create
            || !folder.Exists
            || IsIgnoredDirectory(folder)
            || !IsStorable(folder.FullName, db.PathLengthLimit)
        )
        {
            return id;
        }

        var entry = await FindOrCreateDirectoryAsync(db, folder, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return entry.Id;
    }

    /// <summary>What the index holds of a folder and its sub-folders.</summary>
    public async Task<IndexedFolderStats> GetStatsAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var files = db.Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, folder));
        return new IndexedFolderStats(
            await db.Directories.AnyAsync(d => d.FullName == folder, cancellationToken),
            await db.Directories.CountAsync(
                SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, folder),
                cancellationToken
            ),
            await files.CountAsync(cancellationToken),
            await files.CountAsync(f => f.TagLinks.Any(), cancellationToken),
            await files.CountAsync(MissingFileRecorder.HasWhatFollows, cancellationToken)
        );
    }
}
