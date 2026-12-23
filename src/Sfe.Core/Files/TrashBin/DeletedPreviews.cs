using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The thumbnails, pictures shown (HEIC, RAW) and trickplay of deleted files, deleted in the background (a folder can
/// hold many).
/// </summary>
public sealed class DeletedPreviews(ThumbnailService thumbnails, TrickplayService trickplay, ILogger<Trash> logger)
{
    private readonly Lock _gate = new();
    private Task _deletes = Task.CompletedTask;

    /// <summary>Caches of deleted files still being deleted in the background; for tests.</summary>
    internal Task CacheDeletes
    {
        get
        {
            lock (_gate)
                return _deletes;
        }
    }

    /// <summary>
    /// The cached previews of <paramref name="files"/> (full paths) deleted after those queued before.
    /// </summary>
    internal void DeleteLater(IReadOnlyList<string> files)
    {
        if (files.Count == 0)
            return;
        lock (_gate)
        {
            _deletes = _deletes.ContinueWith(
                _ => DeleteAll(files),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default
            );
        }
    }

    private void DeleteAll(IReadOnlyList<string> files)
    {
        foreach (var file in files)
        {
            try
            {
                Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug(ex, "Could not delete the cached previews of {File}", file);
            }
        }
    }

    private void Delete(string file)
    {
        File.Delete(thumbnails.GetCachePath(file));
        File.Delete(thumbnails.GetShownPicturePath(file));
        var folder = trickplay.GetCacheFolder(file);
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }
}
