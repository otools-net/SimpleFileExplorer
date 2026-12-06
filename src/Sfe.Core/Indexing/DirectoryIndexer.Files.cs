using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The files of one folder brought in line with the disk, for a scan.</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>A folder whose files a scan synchronizes.</summary>
    /// <param name="Db">The index being written.</param>
    /// <param name="DirectoryId">Its index row, saved.</param>
    /// <param name="Info">The folder on the disk.</param>
    /// <param name="Defaults">Its default tags, given to the files entering the index.</param>
    /// <param name="MaxPathLength">Longest path the database keeps; null for no limit.</param>
    /// <param name="Progress">The scan's counters.</param>
    private sealed record FolderFiles(
        SfeDbContext Db,
        int DirectoryId,
        DirectoryInfo Info,
        int[] Defaults,
        int? MaxPathLength,
        ScanProgress Progress
    );

    private sealed record IndexedFile(
        int Id,
        string FullName,
        long Size,
        DateTime LastWriteTime,
        string? Sha1,
        int? Width,
        int? Height,
        double? Duration,
        int? HealthFlags,
        int? DetailsVersion
    );

    private async Task SynchronizeFilesAsync(FolderFiles folder, CancellationToken cancellationToken)
    {
        // Only what the comparison needs, untracked: a folder can hold a million files.
        var indexed = await folder
            .Db.Files.AsNoTracking()
            .Where(f => f.DirectoryId == folder.DirectoryId)
            .Select(f => new IndexedFile(
                f.Id,
                f.FullName,
                f.Size,
                f.LastWriteTime,
                f.Sha1,
                f.Width,
                f.Height,
                f.Duration,
                f.HealthFlags,
                f.DetailsVersion
            ))
            .ToDictionaryAsync(f => f.FullName, LibraryPaths.PathComparer, cancellationToken);

        var seen = await WriteFilesAsync(folder, indexed, cancellationToken);

        // By the names read, in this folder: a file renamed or moved meanwhile (its row follows it) is not removed.
        var removed = indexed.Values.Where(f => !seen.Contains(f.FullName)).Select(f => f.FullName).ToList();
        foreach (var batch in removed.Chunk(SaveBatchSize))
        {
            var files = folder.Db.Files.Where(f => f.DirectoryId == folder.DirectoryId && batch.Contains(f.FullName));
            folder.Progress.AddRemoved(
                await MissingFileRecorder.DeleteAsync(
                    folder.Db,
                    files,
                    files.ExecuteDeleteAsync,
                    RememberMissing,
                    cancellationToken
                )
            );
        }
    }

    /// <summary>Adds the new files of the folder to the index and reads again those that changed.</summary>
    /// <returns>The files of the folder that the index keeps.</returns>
    private async Task<HashSet<string>> WriteFilesAsync(
        FolderFiles folder,
        Dictionary<string, IndexedFile> indexed,
        CancellationToken cancellationToken
    )
    {
        var db = folder.Db;
        var pending = 0;
        var seen = new HashSet<string>(LibraryPaths.PathComparer);
        foreach (var file in folder.Info.EnumerateFiles("*", browser.EnumerationOptions))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsKept(file, folder.MaxPathLength))
                continue;

            seen.Add(file.FullName);
            indexed.TryGetValue(file.FullName, out var known);
            var changed =
                known is null || known.Size != file.Length || !SameTimestamp(known.LastWriteTime, file.LastWriteTime);
            var resolution = ReadsResolution(file);
            if (!changed && IsComplete(file, known!, resolution))
                continue;

            var entry = Track(folder, known, file);
            if (changed)
            {
                // The size and length of the old content no longer hold.
                entry.Width = null;
                entry.Height = null;
                entry.Duration = null;
                // Its picture hash too: the "Hash pictures" task makes it again.
                if (known is not null)
                    PictureHashes.PictureHashBackfill.MarkWritten(db.Entry(entry));
            }

            await CopyAsync(
                file,
                entry,
                fingerprint: Scan.ComputeHashes && (changed || !FileFingerprint.IsCurrent(entry.Sha1)),
                resolution: resolution && LacksMediaProperties(file, entry.Width, entry.Duration),
                cancellationToken
            );
            if (ReadsDetails(file) && (changed || PhotoDetailsColumns.AreDue(known!.DetailsVersion)))
            {
                CopyDetails(file, entry, isNew: known is null);
                if (known is not null)
                    PhotoDetailsColumns.MarkWritten(db.Entry(entry));
            }
            folder.Progress.AddFile();

            // Saved in batches: the work done on a huge folder is kept as it goes, and the change tracker stays small.
            if (++pending >= SaveBatchSize)
            {
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
                pending = 0;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return seen;
    }

    /// <summary>The file goes in the index: not ignored, and its path not too long (logged).</summary>
    private bool IsKept(FileInfo file, int? maxPathLength)
    {
        if (IsIgnoredFile(file))
            return false;
        if (IsStorable(file.FullName, maxPathLength))
            return true;
        logger.LogWarning("Skipping {File}: path longer than {Max} characters", file.FullName, maxPathLength);
        return false;
    }

    /// <summary>
    /// An unchanged file has what the scan reads: its fingerprint (when scans compute them), its media properties
    /// (when they can be read) and its health flags (files indexed before them get them now).
    /// </summary>
    private bool IsComplete(FileInfo file, IndexedFile known, bool resolution) =>
        known.HealthFlags is not null
        && (FileFingerprint.IsCurrent(known.Sha1) || !Scan.ComputeHashes)
        && (!LacksMediaProperties(file, known.Width, known.Duration) || !resolution);

    /// <summary>The index entry of the file, new or attached with its stored values.</summary>
    private static FileEntry Track(FolderFiles folder, IndexedFile? known, FileInfo file)
    {
        if (known is null)
        {
            var added = NewEntry(file.FullName, folder.DirectoryId, folder.Defaults);
            folder.Db.Files.Add(added);
            return added;
        }

        // Attached with its stored values, so that only the columns that change are written.
        var entry = new FileEntry
        {
            Id = known.Id,
            FullName = known.FullName,
            DirectoryId = folder.DirectoryId,
            Size = known.Size,
            LastWriteTime = known.LastWriteTime,
            Sha1 = known.Sha1,
            Width = known.Width,
            Height = known.Height,
            Duration = known.Duration,
            HealthFlags = known.HealthFlags,
        };
        folder.Db.Files.Attach(entry);
        return entry;
    }
}
