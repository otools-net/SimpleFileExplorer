using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>
/// The cached previews (thumbnails, trickplay, with the video fingerprints) following moved files: at once for a file,
/// in the background for a folder.
/// </summary>
public sealed class PreviewCacheMoves(
    IDbContextFactory<SfeDbContext> dbFactory,
    ThumbnailService thumbnails,
    TrickplayService trickplay,
    ILogger<PathMoves> logger
)
{
    /// <summary>Index rows read per round trip when the caches of a folder's files move.</summary>
    private const int CacheBatchSize = 1000;

    private readonly Lock _cacheGate = new();

    private Task _cacheMoves = Task.CompletedTask;

    /// <summary>The caches of moved folders still moving, in the background (for tests).</summary>
    internal Task CacheMoves
    {
        get
        {
            lock (_cacheGate)
                return _cacheMoves;
        }
    }

    /// <summary>The caches of what <paramref name="move"/> moved follow it.</summary>
    internal void Follow(PathMove move)
    {
        if (move.IsFolder)
            QueueCacheMoves(move.From, move.To);
        else
            MoveCache(move.From, move.To);
    }

    private void QueueCacheMoves(string from, string to)
    {
        lock (_cacheGate)
        {
            _cacheMoves = _cacheMoves
                .ContinueWith(
                    _ => TryMoveCachesAsync(from, to),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default
                )
                .Unwrap();
        }
    }

    /// <summary>
    /// The caches of the files of a moved folder follow them, page by page of its index rows (already at their new
    /// place): in the background, as a folder can hold a hundred thousand files. Files not indexed lose theirs, which
    /// are made again when needed.
    /// </summary>
    private async Task TryMoveCachesAsync(string from, string to)
    {
        try
        {
            var lastId = 0;
            while (true)
            {
                await using var db = await dbFactory.CreateDbContextAsync();
                var batch = await db
                    .Files.AsNoTracking()
                    .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, to))
                    .Where(f => f.Id > lastId)
                    .OrderBy(f => f.Id)
                    .Select(f => new { f.Id, f.FullName })
                    .Take(CacheBatchSize)
                    .ToListAsync();
                if (batch.Count == 0)
                    break;
                lastId = batch[^1].Id;
                foreach (var file in batch)
                {
                    if (file.FullName.Length >= to.Length)
                        MoveCache(from + file.FullName[to.Length..], file.FullName);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The cached previews of the files of {Folder} could not all follow it", to);
        }
    }

    /// <summary>
    /// The thumbnail, the picture shown for a HEIC or RAW file, and trickplay (with the video's fingerprint) of
    /// <paramref name="oldPath"/> become those of <paramref name="newPath"/>: all are keyed by path and checked
    /// against the file's modification time, which a rename or move keeps. Best effort.
    /// </summary>
    internal void MoveCache(string oldPath, string newPath)
    {
        if (string.Equals(oldPath, newPath, StringComparison.Ordinal))
            return;
        try
        {
            MoveFile(thumbnails.GetCachePath(oldPath), thumbnails.GetCachePath(newPath));
            MoveFile(thumbnails.GetShownPicturePath(oldPath), thumbnails.GetShownPicturePath(newPath));

            var oldTrickplay = trickplay.GetCacheFolder(oldPath);
            var newTrickplay = trickplay.GetCacheFolder(newPath);
            if (oldTrickplay != newTrickplay && Directory.Exists(oldTrickplay))
            {
                if (Directory.Exists(newTrickplay))
                    Directory.Delete(newTrickplay, recursive: true);
                Directory.CreateDirectory(Path.GetDirectoryName(newTrickplay)!);
                Directory.Move(oldTrickplay, newTrickplay);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Could not move the cached previews of {Old} to {New}", oldPath, newPath);
        }
    }

    private static void MoveFile(string from, string to)
    {
        if (from == to || !File.Exists(from))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(from, to, overwrite: true);
    }
}
