using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// The chapters and the sound and subtitle tracks of the library's videos (agents/docs/features/video-tracks.md):
/// asked of ffmpeg when a player opens a video, kept in memory for the last <see cref="CacheSize"/> videos while
/// their size and date stay the same. Nothing without ffmpeg (<see cref="VideoTracks.None"/>).
/// </summary>
public sealed class VideoTrackReader(
    LibraryPaths paths,
    MediaClassifier classifier,
    MediaDimensions media,
    Ffmpeg ffmpeg,
    ILogger<VideoTrackReader> logger
)
{
    /// <summary>Videos kept: a player asks once per video it opens.</summary>
    public const int CacheSize = 256;

    private readonly ConcurrentDictionary<string, (long Size, DateTime Modified, VideoTracks Tracks)> _cache = new(
        LibraryPaths.PathComparer
    );

    /// <summary>
    /// The full path of the video at <paramref name="path"/> (relative to the root); false when it is not a video
    /// file of the library.
    /// </summary>
    public bool TryResolve(string path, [NotNullWhen(true)] out string? fullPath)
    {
        fullPath = null;
        if (
            !paths.TryResolve(path, out var resolved)
            || !File.Exists(resolved)
            || classifier.Classify(Path.GetExtension(resolved)) != ItemKind.Video
        )
        {
            return false;
        }

        fullPath = resolved;
        return true;
    }

    /// <summary>
    /// The chapters and tracks of the video at <paramref name="fullPath"/> (<see cref="TryResolve"/>); none when
    /// ffmpeg is missing or can't read it now.
    /// </summary>
    public async Task<VideoTracks> ReadAsync(string fullPath, CancellationToken cancellationToken)
    {
        if (!ffmpeg.IsAvailable)
            return VideoTracks.None;
        var file = new FileInfo(fullPath);
        if (
            _cache.TryGetValue(fullPath, out var cached)
            && cached.Size == file.Length
            && cached.Modified == file.LastWriteTimeUtc
        )
        {
            return cached.Tracks;
        }

        try
        {
            var tracks = VideoTracksParser.Parse(await media.ProbeAsync(fullPath, cancellationToken));
            if (_cache.Count >= CacheSize)
                _cache.Clear();
            _cache[fullPath] = (file.Length, file.LastWriteTimeUtc, tracks);
            return tracks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            // Not kept: a busy drive may answer next time.
            logger.LogWarning(ex, "Cannot read the chapters and tracks of {File}", fullPath);
            return VideoTracks.None;
        }
    }
}
