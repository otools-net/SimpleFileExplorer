using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// Files indexed one by one, outside scans: added when something needs them indexed (tags), read again when changed.
/// </summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>
    /// Raised once files entered the index outside scans (<see cref="IndexFilesAsync"/>), in the flow that indexed
    /// them: webhooks are told (handlers only queue it).
    /// </summary>
    public event Action<NewFiles>? FilesAdded;

    /// <summary>
    /// Adds the given files (and their folders) to the index when they are missing, without synchronizing the rest
    /// of their folders: tagging a file of a folder holding a million files must not index the whole folder.
    /// </summary>
    /// <returns>Index id of each file that is (now) indexed; ignored files and too long paths are left out.</returns>
    public async Task<Dictionary<string, int>> IndexFilesAsync(
        IReadOnlyCollection<string> fullPaths,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await FileIdsAsync(db, fullPaths, cancellationToken);
        var missing = fullPaths.Where(f => !ids.ContainsKey(f)).ToList();
        if (missing.Count == 0)
            return ids;

        foreach (var folder in missing.GroupBy(f => Path.GetDirectoryName(f)!, LibraryPaths.PathComparer))
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await AddFilesAsync(db, new DirectoryInfo(folder.Key), folder.ToList(), cancellationToken);
                    break;
                }
                catch (DbUpdateException) when (attempt < 3)
                {
                    // A scan, or another request indexing the same files (a player's report and a marker), added
                    // the folder or some of the files first: start again from its rows. Twice: the folder can be
                    // taken on the first attempt and a file on the second.
                }
                finally
                {
                    db.ChangeTracker.Clear();
                }
            }
        }

        return await FileIdsAsync(db, fullPaths, cancellationToken);
    }

    /// <summary>
    /// Reads again what the index keeps of a file whose content changed in place (an editor saved it): size, times, and
    /// its fingerprint when the scans compute them (duplicates are found by size and fingerprint). Its id, tags and
    /// everything else stay; a file the index doesn't have stays out of it.
    /// </summary>
    public async Task RefreshFileAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db.Files.FirstOrDefaultAsync(f => f.FullName == fullPath, cancellationToken);
        var file = new FileInfo(fullPath);
        if (entry is null || !file.Exists)
            return;
        await CopyAsync(
            file,
            entry,
            fingerprint: Scan.ComputeHashes,
            resolution: ReadsResolution(file),
            cancellationToken
        );
        if (ReadsDetails(file))
            CopyDetails(file, entry, isNew: false);
        else if (ReadsMusicTags(file))
            CopyMusicTags(file, entry);
        // The old content's picture hash: the "Hash pictures" task makes it again.
        entry.PictureHash = null;
        entry.PictureHashVersion = null;
        // The old content's fingerprint would group it with its former duplicates.
        if (!Scan.ComputeHashes)
            entry.Sha1 = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task AddFilesAsync(
        SfeDbContext db,
        DirectoryInfo folder,
        List<string> files,
        CancellationToken cancellationToken
    )
    {
        var maxPathLength = db.PathLengthLimit;
        if (!folder.Exists || IsIgnoredDirectory(folder) || !IsStorable(folder.FullName, maxPathLength))
            return;

        var directory = await FindOrCreateDirectoryAsync(db, folder, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var indexed = await FileIdsAsync(db, files, cancellationToken);
        var defaults = await defaultTags.ForFolderAsync(folder.FullName, cancellationToken);
        var added = new List<string>();
        foreach (var path in files.Where(f => !indexed.ContainsKey(f)))
        {
            var file = new FileInfo(path);
            if (!file.Exists || IsIgnoredFile(file) || !IsStorable(file.FullName, maxPathLength))
                continue;
            var entry = NewEntry(file.FullName, directory.Id, defaults);
            await CopyAsync(
                file,
                entry,
                fingerprint: Scan.ComputeHashes,
                resolution: ReadsResolution(file),
                cancellationToken
            );
            if (ReadsDetails(file))
                CopyDetails(file, entry, isNew: true);
            else if (ReadsMusicTags(file))
                CopyMusicTags(file, entry);
            db.Files.Add(entry);
            added.Add(file.FullName);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (added.Count > 0)
            FilesAdded?.Invoke(new NewFiles(added.Count, added.Take(NewFiles.MaxSamples).ToList()));
    }

    private static async Task<Dictionary<string, int>> FileIdsAsync(
        SfeDbContext db,
        IReadOnlyCollection<string> fullPaths,
        CancellationToken cancellationToken
    ) =>
        (
            await db
                .Files.Where(f => fullPaths.Contains(f.FullName))
                .Select(f => new { f.FullName, f.Id })
                .ToListAsync(cancellationToken)
        ).ToDictionary(f => f.FullName, f => f.Id, LibraryPaths.PathComparer);
}
