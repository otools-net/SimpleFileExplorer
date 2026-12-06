using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The writing of the library's copies (<see cref="FileJobs"/>, agents/docs/features/move-and-copy.md): a file, or a
/// folder's tree (links never followed, work folders never copied, folders the person may not see left out), then
/// what SFE knows of the originals given to the copies: previews, tags when asked, index rows.
/// </summary>
public sealed class LibraryCopies(
    IDbContextFactory<SfeDbContext> dbFactory,
    WorkFolder work,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ThumbnailService thumbnails,
    TrickplayService trickplay,
    ILogger<FileJobs> logger
)
{
    private const int CopyBuffer = 1 << 20;

    /// <summary>
    /// Copies the folder <c>copy.Source</c> into <c>copy.Destination</c>, made here; what is left out (links, work
    /// folders, folders the person may not see) is added to <c>copy.Skipped</c>.
    /// </summary>
    internal async Task FolderAsync(JobRun job, FolderCopy copy, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(copy.Destination);
        foreach (
            var entry in new DirectoryInfo(copy.Source).EnumerateFileSystemInfos(
                "*",
                new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true }
            )
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entryPath = LibraryClashes.Join(copy.SourcePath, entry.Name);
            // Links are never followed (nor made, which needs a privilege on Windows); work folders never copied.
            if (entry.LinkTarget is not null || work.Contains(entry.FullName))
            {
                copy.Skipped.Add(entryPath);
                continue;
            }
            if (entry is DirectoryInfo)
            {
                // A folder the person may not see (or whose files they may not open) is left out.
                if (!await job.Access.MayAsync(entryPath, Rights.ViewFiles))
                {
                    copy.Skipped.Add(entryPath);
                    continue;
                }
                var below = copy with
                {
                    Source = entry.FullName,
                    SourcePath = entryPath,
                    Destination = Path.Combine(copy.Destination, entry.Name),
                };
                await FolderAsync(job, below, cancellationToken);
            }
            else
            {
                try
                {
                    await FileAsync(job, entry.FullName, Path.Combine(copy.Destination, entry.Name), cancellationToken);
                }
                catch (UnreadableException ex) when (ex.Inside is null)
                {
                    throw new UnreadableException(entryPath, ex.InnerException!);
                }
            }
        }
    }

    /// <summary>
    /// Copies the file <paramref name="source"/> to <paramref name="destination"/>, counting its bytes, with its
    /// modification time; nothing half written stays.
    /// </summary>
    internal static async Task FileAsync(
        JobRun job,
        string source,
        string destination,
        CancellationToken cancellationToken
    )
    {
        await using var input = OpenSource(source);
        try
        {
            await using var output = new FileStream(
                destination,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                CopyBuffer,
                FileOptions.Asynchronous
            );
            var buffer = new byte[CopyBuffer];
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                job.AddBytes(read);
            }
        }
        catch when (File.Exists(destination))
        {
            File.Delete(destination);
            throw;
        }
        File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(source));
    }

    /// <summary>The original opened for reading; refused, an <see cref="UnreadableException"/>.</summary>
    private static FileStream OpenSource(string source)
    {
        try
        {
            return new FileStream(
                source,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                CopyBuffer,
                FileOptions.Asynchronous | FileOptions.SequentialScan
            );
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnreadableException(null, ex);
        }
    }

    /// <summary>
    /// The copy <c>copy.Destination</c> of <c>copy.Source</c>, whole and named: indexed (a file now, a folder added to
    /// the job's <see cref="JobRun.CopiedFolders"/> for a scan), with the originals' previews and, when asked, their
    /// tags.
    /// </summary>
    internal async Task AfterAsync(JobRun job, JobItem copy, CancellationToken cancellationToken)
    {
        var (source, destination) = (copy.Source, copy.Destination);
        browser.Invalidate(Path.GetDirectoryName(destination)!);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Previews and tags come from the originals' index rows (at most what was indexed).
        var originals = await db
            .Files.AsNoTracking()
            .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, source))
            .Select(f => new Original(f.Id, f.FullName))
            .ToListAsync(cancellationToken);
        foreach (var original in originals)
            CopyCache(original.FullName, destination + original.FullName[source.Length..]);
        if (job.Request.KeepTags)
            await CopyTagsAsync(db, originals, source, destination, cancellationToken);

        if (copy.IsFolder)
            job.CopiedFolders.Add(copy.DestinationPath);
        else
            await indexer.IndexFilesAsync([destination], cancellationToken);
    }

    /// <summary>
    /// The tags of the originals given to their copies, once indexed; tags a copy has already (the default tags of its
    /// folder) are not added twice.
    /// </summary>
    private async Task CopyTagsAsync(
        SfeDbContext db,
        List<Original> originals,
        string source,
        string destination,
        CancellationToken cancellationToken
    )
    {
        var tagged = (await TagLinksAsync(db, [.. originals.Select(o => o.Id)], cancellationToken))
            .GroupBy(l => l.FileId)
            .ToDictionary(
                g => destination + originals.First(o => o.Id == g.Key).FullName[source.Length..],
                g => g.Select(l => l.TagId).ToList(),
                LibraryPaths.PathComparer
            );
        if (tagged.Count == 0)
            return;

        var copies = await indexer.IndexFilesAsync([.. tagged.Keys], cancellationToken);
        // Indexed, the copies may have the default tags of their folder already.
        var existing = (await TagLinksAsync(db, [.. copies.Values], cancellationToken)).ToHashSet();
        foreach (var (file, tagIds) in tagged)
        {
            if (!copies.TryGetValue(file, out var fileId))
                continue;
            foreach (var tagId in tagIds.Where(t => !existing.Contains((fileId, t))))
                db.FileTags.Add(new FileTag { FileId = fileId, TagId = tagId });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The tag links of the files <paramref name="fileIds"/>.</summary>
    private static async Task<List<(int FileId, int TagId)>> TagLinksAsync(
        SfeDbContext db,
        List<int> fileIds,
        CancellationToken cancellationToken
    )
    {
        var links = await db
            .FileTags.AsNoTracking()
            .Where(l => fileIds.Contains(l.FileId))
            .Select(l => new { l.FileId, l.TagId })
            .ToListAsync(cancellationToken);
        return [.. links.Select(l => (l.FileId, l.TagId))];
    }

    /// <summary>The index row of a file copied: its id and full path.</summary>
    private sealed record Original(int Id, string FullName);

    /// <summary>
    /// The thumbnail, the picture shown (HEIC, RAW) and trickplay of a copy are those of its original (same content,
    /// same modification time).
    /// </summary>
    private void CopyCache(string original, string copy)
    {
        try
        {
            CopyFile(thumbnails.GetCachePath(original), thumbnails.GetCachePath(copy));
            CopyFile(thumbnails.GetShownPicturePath(original), thumbnails.GetShownPicturePath(copy));
            var frames = trickplay.GetCacheFolder(original);
            if (Directory.Exists(frames))
            {
                var target = trickplay.GetCacheFolder(copy);
                Directory.CreateDirectory(target);
                foreach (var file in Directory.EnumerateFiles(frames))
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Could not copy the cached previews of {File}", original);
        }
    }

    private static void CopyFile(string from, string to)
    {
        if (!File.Exists(from))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Copy(from, to, overwrite: true);
    }
}
