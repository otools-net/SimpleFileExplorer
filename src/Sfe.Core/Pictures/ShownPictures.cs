using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Pictures.Raw;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// The JPEG the viewer shows for a HEIC or RAW file, which browsers (but Safari for HEIC) can't show: a RAW file's
/// preview turned by its orientation (no decoding), a HEIC picture decoded by ffmpeg; and for a Photoshop, Illustrator
/// or EPS file, the picture SFE takes out of it (agents/docs/features/design-files.md). Made once, kept in the cache as
/// the thumbnails are (<see cref="ShownPictureCache"/>): made again when the file changes, moved, copied and deleted
/// with it. An empty cache file means the file has no picture SFE can show.
/// </summary>
public sealed class ShownPictures(
    ThumbnailService thumbnails,
    PictureDecoding decoding,
    ShownPictureRenderer renderer,
    ShownPictureCache cache,
    ILogger<ShownPictures> logger
)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, TaskCompletionSource<bool>> _jobs = new(LibraryPaths.PathComparer);

    /// <summary>
    /// The files that have a picture here: HEIC and RAW pictures, and design files (PSD, AI, EPS) whose picture SFE
    /// takes out of them (<see cref="Design.DesignFormats.HasShownPicture"/>).
    /// </summary>
    public static bool HasShownPicture(string extension) =>
        PictureFormats.IsConverted(extension) || Design.DesignFormats.HasShownPicture(extension);

    /// <summary>
    /// The cached JPEG of a HEIC, RAW or design file (<paramref name="source"/>: its full path, in the library); null
    /// when there is none (other files too).
    /// </summary>
    public async Task<string?> GetAsync(string source, CancellationToken cancellationToken = default)
    {
        var info = new FileInfo(source);
        if (!info.Exists || !HasShownPicture(info.Extension))
            return null;
        var cacheFile = thumbnails.GetShownPicturePath(source);
        if (ThumbnailService.IsFresh(cacheFile, info))
            return new FileInfo(cacheFile).Length > 0 ? cacheFile : null;

        // Requests for the same file share one making; it goes on when one of them is cancelled.
        TaskCompletionSource<bool> job;
        var start = false;
        lock (_gate)
        {
            if (!_jobs.TryGetValue(cacheFile, out job!))
            {
                _jobs[cacheFile] = job = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously
                );
                start = true;
            }
        }

        if (start)
            _ = Task.Run(() => MakeAsync(source, cacheFile, job), CancellationToken.None);
        return await job.Task.WaitAsync(cancellationToken) ? cacheFile : null;
    }

    private async Task MakeAsync(string source, string cacheFile, TaskCompletionSource<bool> job)
    {
        var made = false;
        try
        {
            var picture = PictureFormats.IsRaw(Path.GetExtension(source))
                ? FromRaw(source)
                : await FromDecodedAsync(source);
            if (picture is null)
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
            var temp = cacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temp, picture);
            File.Move(temp, cacheFile, overwrite: true);
            cache.Added(picture.Length);
            made = picture.Length > 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nothing cached: the next view tries again.
            logger.LogWarning(ex, "The picture of {File} could not be made", source);
        }
        finally
        {
            // Removed before completing: a request arriving now starts a new making, which finds the fresh file.
            lock (_gate)
                _jobs.Remove(cacheFile);
            job.TrySetResult(made);
        }
    }

    /// <summary>The preview, turned; empty when the file has none.</summary>
    private byte[] FromRaw(string source)
    {
        if (decoding.Raws.Find(source) is not { } preview || decoding.Raws.Read(source, preview) is not { } jpeg)
            return [];
        try
        {
            return JpegOrientation.Apply(jpeg, preview.Orientation);
        }
        catch (FormatException ex)
        {
            logger.LogDebug(ex, "The preview of {File} is not a JPEG whose segments can be read", source);
            return [];
        }
    }

    /// <summary>
    /// The picture decoded by ffmpeg (HEIC, design files); empty when it can't be; null when ffmpeg is missing (try
    /// later).
    /// </summary>
    private async Task<byte[]?> FromDecodedAsync(string source)
    {
        if (!renderer.IsAvailable)
            return null;
        return decoding.Open(source) is { } picture
            ? await renderer.RenderAsync(picture, source, CancellationToken.None)
            : [];
    }
}
