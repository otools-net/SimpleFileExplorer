using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// The folder of the pictures shown for HEIC and RAW files (<c>{Thumbnails:CacheDirectory}/pictures/</c>, laid out as
/// the thumbnails: <see cref="Thumbnails.ThumbnailService.GetShownPicturePath"/>), kept under
/// <see cref="MaxBytes"/>: past it, the pictures made longest ago are deleted, down to 90 %. They are made again when
/// viewed. Its size is measured once, then counted as pictures are added.
/// </summary>
public sealed class ShownPictureCache(IOptionsMonitor<SfeOptions> options, ILogger<ShownPictureCache> logger)
{
    /// <summary>The folder's name in the cache folder.</summary>
    public const string FolderName = "pictures";

    /// <summary>
    /// Trimming goes down to this share of the limit, so that the next pictures don't trim again at once.
    /// </summary>
    private const double TrimTo = 0.9;

    private readonly Lock _gate = new();
    private long? _bytes;

    /// <summary>The most the pictures may take: 2 GB, a few thousand photos.</summary>
    internal long MaxBytes { get; init; } = 2L << 30;

    /// <summary>The folder (full path).</summary>
    public string Folder => Path.Combine(options.CurrentValue.Thumbnails.CacheDirectory, FolderName);

    /// <summary>
    /// A picture of <paramref name="bytes"/> was written: the oldest go when the folder is over its limit.
    /// </summary>
    public void Added(long bytes)
    {
        lock (_gate)
        {
            _bytes = (_bytes ?? Measure()) + bytes;
            if (_bytes > MaxBytes)
                _bytes = Trim((long)(MaxBytes * TrimTo));
        }
    }

    private long Measure() => Pictures().Sum(file => file.Length);

    private IEnumerable<FileInfo> Pictures()
    {
        var folder = new DirectoryInfo(Folder);
        return folder.Exists ? folder.EnumerateFiles("*.jpg", SearchOption.AllDirectories) : [];
    }

    /// <summary>Deletes the pictures made longest ago until they take <paramref name="target"/> at most.</summary>
    /// <returns>What they take then.</returns>
    private long Trim(long target)
    {
        var pictures = Pictures().OrderByDescending(file => file.LastWriteTimeUtc).ToList();
        long kept = 0;
        var deleted = 0;
        foreach (var picture in pictures)
        {
            if (kept + picture.Length <= target)
            {
                kept += picture.Length;
                continue;
            }

            try
            {
                picture.Delete();
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Being served now: kept, counted.
                kept += picture.Length;
            }
        }

        logger.LogInformation("{Count} pictures shown for HEIC and RAW files deleted from the cache", deleted);
        return kept;
    }
}
