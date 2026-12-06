using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Pictures.Office;

namespace Otools.Net.Sfe.Core.Thumbnails;

/// <summary>
/// JPEG previews for videos and images, rendered with ffmpeg and cached on disk. The cache layout is
/// <c>{k[0..2]}/{k[2..4]}/{k[4..]}.bin</c> with <c>k</c> = <see cref="CacheKey(string)"/>: two levels of 256 folders
/// keep every folder small whatever the library's shape. An empty file means "no thumbnail". Keys are lower-cased only
/// on case-insensitive file systems (Windows): a path finds its thumbnail whatever its case.
/// </summary>
public sealed class ThumbnailService
{
    private readonly LibraryPaths _paths;
    private readonly MediaClassifier _classifier;
    private readonly IOptionsMonitor<SfeOptions> _options;
    private readonly ILogger<ThumbnailService> _logger;
    private readonly FfmpegLimits _limits;
    private readonly Lock _jobsGate = new();
    private readonly Dictionary<string, Job> _jobs = new(LibraryPaths.PathComparer);
    private readonly Ffmpeg _ffmpeg;
    private readonly PictureDecoding _pictures;
    private CancellationTokenSource _cancel = new();
    private int _rendering;

    /// <summary>The service; it follows changes of the thumbnail settings.</summary>
    public ThumbnailService(
        LibraryPaths paths,
        MediaClassifier classifier,
        Ffmpeg ffmpeg,
        PictureDecoding pictures,
        IOptionsMonitor<SfeOptions> options,
        FfmpegLimits limits,
        ILogger<ThumbnailService> logger
    )
    {
        _paths = paths;
        _classifier = classifier;
        _options = options;
        _logger = logger;
        _limits = limits;
        _ffmpeg = ffmpeg;
        _pictures = pictures;
    }

    private ThumbnailOptions Options => _options.CurrentValue.Thumbnails;

    /// <summary>Limits concurrent ffmpeg runs, for every library together (<see cref="FfmpegLimits"/>).</summary>
    private SemaphoreSlim Concurrency() => _limits.Thumbnails(Options.MaxConcurrency);

    /// <summary>Thumbnails are turned on in the settings.</summary>
    public bool IsEnabled => Options.Enabled;

    /// <summary>True when thumbnails can be generated (enabled and ffmpeg found).</summary>
    public bool IsAvailable => Options.Enabled && _ffmpeg.IsAvailable;

    /// <returns>Path of the cached JPEG, or null when no thumbnail can be provided.</returns>
    public async Task<string?> GetAsync(string? relativePath, CancellationToken cancellationToken = default)
    {
        if (!Options.Enabled || !_paths.TryResolve(relativePath, out var source))
            return null;

        var sourceInfo = new FileInfo(source);
        var kind = _classifier.Classify(sourceInfo.Extension);
        // Pictures, videos, and the office documents that may hold a picture of their own.
        var thumbnailed =
            kind is ItemKind.Video or ItemKind.Image
            || (kind == ItemKind.File && OfficeFormats.IsOffice(sourceInfo.Extension));
        if (!sourceInfo.Exists || !thumbnailed)
            return null;

        var cacheFile = GetCachePath(source);
        if (IsFresh(cacheFile, sourceInfo))
            return new FileInfo(cacheFile).Length > 0 ? cacheFile : null;

        // Folders excluded from thumbnails keep the ones already made, and get no new ones.
        if (
            !IsAvailable
            || FolderExclusions
                .Of(_options.CurrentValue)
                .IsExcluded(ExclusionKind.Thumbnails, _paths, sourceInfo.DirectoryName!)
        )
        {
            return null;
        }

        // Concurrent requests for the same file share a single ffmpeg run.
        Job job;
        var start = false;
        lock (_jobsGate)
        {
            if (!_jobs.TryGetValue(cacheFile, out job!))
            {
                _jobs[cacheFile] = job = new Job();
                start = true;
            }

            job.Waiters++;
        }

        if (start)
            _ = RunAsync(job, source, kind, cacheFile);

        try
        {
            return await job.Result.Task.WaitAsync(cancellationToken) ? cacheFile : null;
        }
        finally
        {
            lock (_jobsGate)
                job.Waiters--;
        }
    }

    /// <summary>A thumbnail being rendered, or waiting for its turn, and the requests waiting for it.</summary>
    private sealed class Job
    {
        /// <summary>Guarded by <c>_jobsGate</c>.</summary>
        public int Waiters;
        public TaskCompletionSource<bool> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Thumbnails being rendered, and those waiting for their turn.</summary>
    public (int Rendering, int Waiting) Activity
    {
        get
        {
            lock (_jobsGate)
            {
                var rendering = Volatile.Read(ref _rendering);
                return (rendering, Math.Max(0, _jobs.Count - rendering));
            }
        }
    }

    /// <summary>
    /// Stops the thumbnails being rendered and drops those waiting (from the "Background tasks" dialog). Nothing is
    /// cached for them: the listings ask again for the ones they still show.
    /// </summary>
    /// <returns>false when there was nothing to stop.</returns>
    public bool CancelAll()
    {
        int jobs;
        lock (_jobsGate)
            jobs = _jobs.Count;
        Interlocked.Exchange(ref _cancel, new CancellationTokenSource()).Cancel();
        if (jobs > 0)
            _logger.LogInformation("{Count} thumbnails cancelled", jobs);
        return jobs > 0;
    }

    private async Task RunAsync(Job job, string source, ItemKind kind, string cacheFile)
    {
        var rendered = false;
        var concurrency = Concurrency();
        var cancellationToken = _cancel.Token;
        var entered = false;
        try
        {
            await concurrency.WaitAsync(cancellationToken);
            entered = true;
            // Scrolling quickly through a large folder requests many thumbnails, and the browser cancels the ones
            // that leave the screen: don't run ffmpeg for a picture nobody waits for any more. The job is dropped
            // under the lock, so a request arriving later starts a new one.
            lock (_jobsGate)
            {
                if (job.Waiters == 0)
                {
                    _jobs.Remove(cacheFile);
                    return;
                }
            }

            Interlocked.Increment(ref _rendering);
            try
            {
                rendered = await TryGenerateAsync(source, kind, cacheFile, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref _rendering);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelled from the "Background tasks" dialog: nothing is cached, the next request tries again.
        }
        finally
        {
            if (entered)
                concurrency.Release();
            // Removed before completing: a request arriving now starts a new job, which finds the fresh cache file.
            lock (_jobsGate)
            {
                if (_jobs.TryGetValue(cacheFile, out var current) && current == job)
                    _jobs.Remove(cacheFile);
            }

            job.Result.TrySetResult(rendered);
        }
    }

    /// <summary>Where the thumbnail of <paramref name="sourceFullPath"/> is kept.</summary>
    public string GetCachePath(string sourceFullPath) =>
        Path.Combine(Options.CacheDirectory, ShardedPath(CacheKey(sourceFullPath)) + ".bin");

    /// <summary>
    /// Where the picture shown for a HEIC or RAW file is kept (<see cref="ShownPictureCache"/>): beside the thumbnails,
    /// so it follows the file as they do.
    /// </summary>
    public string GetShownPicturePath(string sourceFullPath) =>
        Path.Combine(
            Options.CacheDirectory,
            ShownPictureCache.FolderName,
            ShardedPath(CacheKey(sourceFullPath)) + ".jpg"
        );

    internal static bool IsFresh(string cacheFile, FileInfo source)
    {
        var cache = new FileInfo(cacheFile);
        return cache.Exists && cache.LastWriteTimeUtc >= source.LastWriteTimeUtc;
    }

    /// <summary>
    /// The thumbnail rendered into <paramref name="cacheFile"/>; false when none could be (a failure is logged and
    /// nothing is cached, so the next request tries again).
    /// </summary>
    private async Task<bool> TryGenerateAsync(
        string source,
        ItemKind kind,
        string cacheFile,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var image = await RenderSourceAsync(source, kind, cancellationToken);

            Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
            var temp = cacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temp, image);
            File.Move(temp, cacheFile, overwrite: true);

            if (image.Length == 0)
                _logger.LogInformation("No thumbnail could be rendered for {File}", source);
            return image.Length > 0;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nothing is cached, so the next request tries again.
            _logger.LogWarning(ex, "Thumbnail generation failed for {File}", source);
            return false;
        }
    }

    /// <summary>
    /// The thumbnail of a library file: HEIC and RAW files through what SFE takes out of them
    /// (<see cref="PictureDecoding"/>); a HEIC file SFE doesn't understand is still given to ffmpeg, which may read it
    /// (7.1 and later read HEIF files); a RAW file without preview has none; an office document through the picture
    /// it holds (<see cref="OfficeThumbnails"/>), none without one.
    /// </summary>
    private async Task<byte[]> RenderSourceAsync(string source, ItemKind kind, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(source);
        if (_pictures.Open(source) is { } picture)
            return await RenderAsync([], source, new Render(null, picture), cancellationToken);
        if (PictureFormats.IsRaw(extension) || kind == ItemKind.File)
            return [];
        var input = await _ffmpeg.LibraryInputAsync(source);
        return await RenderFrameAsync(input, source, kind, cancellationToken);
    }

    /// <summary>
    /// The thumbnail of a connection's file in the connections' cache (a picture its provider doesn't thumbnail, a
    /// video played there), in a turn of the server's thumbnail runs; empty when ffmpeg makes none. Only media by
    /// its bytes reaches ffmpeg (<see cref="Ffmpeg.ConnectionInputAsync"/>).
    /// </summary>
    public async Task<byte[]> RenderCachedAsync(
        Connections.Previews.CachedContent content,
        ItemKind kind,
        CancellationToken cancellationToken
    )
    {
        if (!IsAvailable || content.Media is null)
            return [];
        var input = await _ffmpeg.ConnectionInputAsync(content);
        var concurrency = Concurrency();
        await concurrency.WaitAsync(cancellationToken);
        try
        {
            return await RenderFrameAsync(input, content.Key.Name, kind, cancellationToken);
        }
        finally
        {
            concurrency.Release();
        }
    }

    /// <summary>A picture, or a video's frame at <c>VideoSeekSeconds</c> (else its first), as JPEG.</summary>
    private async Task<byte[]> RenderFrameAsync(
        IReadOnlyList<string> input,
        string label,
        ItemKind kind,
        CancellationToken cancellationToken
    )
    {
        var seek = kind == ItemKind.Video ? Options.VideoSeekSeconds : (int?)null;
        var image = await RenderAsync(input, label, new Render(seek, null), cancellationToken);
        // Clips shorter than the seek position produce no frame: fall back to the first one.
        if (image.Length == 0 && seek > 0)
            image = await RenderAsync(input, label, new Render(0, null), cancellationToken);
        return image;
    }

    /// <summary>What a thumbnail is rendered from: a video's second, or a picture SFE feeds to ffmpeg.</summary>
    private sealed record Render(int? SeekSeconds, PictureSource? Picture);

    private async Task<byte[]> RenderAsync(
        IReadOnlyList<string> input,
        string source,
        Render render,
        CancellationToken cancellationToken
    )
    {
        List<string> arguments = ["-hide_banner", "-loglevel", "error"];
        if (render.Picture is null)
            arguments.Add("-nostdin");
        if (render.SeekSeconds is > 0)
            arguments.AddRange(["-ss", render.SeekSeconds.Value.ToString()]);
        arguments.AddRange(render.Picture?.Input ?? input);
        var scale = $"scale='min({Options.Width},iw)':-2";
        arguments.AddRange([
            "-frames:v",
            "1",
            "-vf",
            render.Picture?.FilterChain(scale) ?? scale,
            "-q:v",
            "5",
            "-f",
            "image2",
            "-c:v",
            "mjpeg",
            "pipe:1",
        ]);

        using var output = new MemoryStream();
        var (exitCode, errors) = await _ffmpeg.RunAsync(
            arguments,
            TimeSpan.FromSeconds(Math.Max(1, Options.TimeoutSeconds)),
            output,
            render.Picture?.FeedAsync,
            cancellationToken
        );
        if (exitCode != 0)
        {
            _logger.LogDebug("ffmpeg exited with {Code} on {File}: {Error}", exitCode, source, errors);
            return [];
        }

        return output.ToArray();
    }

    /// <summary>
    /// Cache key of a file (thumbnail and trickplay): lower-case hex SHA1 of <c>{Hash(folder)}/{Hash(file name)}</c>.
    /// Built from the two hashes of the layout before 1.40.0 (one folder per hashed folder), so that the update could
    /// rename those entries without knowing their files (<see cref="Upgrades.Steps.V1_40_0.ShardCacheLayout"/>).
    /// </summary>
    public static string CacheKey(string sourceFullPath)
    {
        var directory = Path.GetDirectoryName(sourceFullPath) ?? string.Empty;
        return CacheKey(Hash(directory), Hash(Path.GetFileName(sourceFullPath)));
    }

    /// <inheritdoc cref="CacheKey(string)"/>
    internal static string CacheKey(string folderHash, string fileHash) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(folderHash + "/" + fileHash)));

    /// <summary>Relative cache path of a key: <c>ab/cd/rest</c> (65 536 folders over two levels).</summary>
    public static string ShardedPath(string key) => Path.Combine(key[..2], key[2..4], key[4..]);

    /// <summary>
    /// Hash of a folder or file name: upper-case hex SHA1 of the (lower-cased) name without trailing separators.
    /// </summary>
    internal static string Hash(string key)
    {
        if (LibraryPaths.IsCaseInsensitiveFileSystem)
            key = key.ToLowerInvariant();
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key.TrimEnd('\\', '/'))));
    }
}
