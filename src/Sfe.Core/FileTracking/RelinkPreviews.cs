using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>The cached previews of a file <see cref="RelinkService"/> found again, moved to its new path.</summary>
/// <param name="thumbnails">The thumbnails' cache.</param>
/// <param name="trickplay">The trickplay frames' cache.</param>
/// <param name="logger">The relinking's: its log lines keep their category.</param>
public sealed class RelinkPreviews(ThumbnailService thumbnails, TrickplayCache trickplay, ILogger<RelinkService> logger)
{
    /// <summary>
    /// Moves the thumbnail and trickplay of the old path to the new one, so they are not rendered again. Both are
    /// keyed by path and checked against the file's modification time, which a move keeps. Best effort.
    /// </summary>
    public void Move(string oldPath, string newPath)
    {
        if (LibraryPaths.PathComparer.Equals(oldPath, newPath))
            return;
        try
        {
            var oldThumbnail = thumbnails.GetCachePath(oldPath);
            var newThumbnail = thumbnails.GetCachePath(newPath);
            if (File.Exists(oldThumbnail) && !File.Exists(newThumbnail))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(newThumbnail)!);
                File.Move(oldThumbnail, newThumbnail);
            }

            var oldTrickplay = trickplay.GetCacheFolder(oldPath);
            var newTrickplay = trickplay.GetCacheFolder(newPath);
            if (Directory.Exists(oldTrickplay) && !Directory.Exists(newTrickplay))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(newTrickplay)!);
                Directory.Move(oldTrickplay, newTrickplay);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Could not move the cached previews of {Old} to {New}", oldPath, newPath);
        }
    }
}
