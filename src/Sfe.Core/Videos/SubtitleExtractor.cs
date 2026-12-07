using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// The text subtitle tracks of the library's videos as WebVTT, taken out by ffmpeg the first time a player asks and
/// kept in the cache folder like trickplay (agents/docs/features/video-tracks.md):
/// <c>{CacheDirectory}/subtitles/{k[0..2]}/{k[2..4]}/{k[4..]}/{size}-{date}-{track}.vtt</c>, the key being the
/// thumbnail's. A file that changed gets new names; the old ones are deleted when a new one is written.
/// </summary>
public sealed class SubtitleExtractor(
    VideoTrackReader tracks,
    Ffmpeg ffmpeg,
    FfmpegLimits limits,
    IOptionsMonitor<SfeOptions> options,
    ILogger<SubtitleExtractor> logger
)
{
    /// <summary>The cache's folder, under the thumbnail cache folder.</summary>
    public const string FolderName = "subtitles";

    /// <summary>Taking a track out reads the whole video: a film on a slow network drive may take minutes.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    /// <summary>Runs going on, by cache file: a second player asking the same track waits for the first run.</summary>
    private readonly ConcurrentDictionary<string, Lazy<Task<bool>>> _running = new(StringComparer.Ordinal);

    /// <summary>
    /// The WebVTT file of subtitle track <paramref name="track"/> (from 0) of the video at <paramref name="fullPath"/>;
    /// null when it has no such text track, ffmpeg is missing, or ffmpeg could not take it out.
    /// </summary>
    public async Task<string?> GetAsync(string fullPath, int track, CancellationToken cancellationToken)
    {
        var video = new FileInfo(fullPath);
        if (!ffmpeg.IsAvailable || !video.Exists)
            return null;
        var file = CacheFile(video, track);
        if (File.Exists(file))
            return file;
        if (File.Exists(file + ".failed"))
            return null;
        var known = await tracks.ReadAsync(fullPath, cancellationToken);
        if (!known.Subtitles.Any(s => s.Index == track && s.Text))
            return null;

        var run = _running.GetOrAdd(file, _ => new Lazy<Task<bool>>(() => ExtractAsync(fullPath, track, file)));
        // The run goes on when this player leaves: the next one finds the file.
        return await run.Value.WaitAsync(cancellationToken) ? file : null;
    }

    /// <summary>Where track <paramref name="track"/> of <paramref name="video"/>, as it is now, is kept.</summary>
    internal string CacheFile(FileInfo video, int track) =>
        Path.Combine(
            options.CurrentValue.Thumbnails.CacheDirectory,
            FolderName,
            ThumbnailService.ShardedPath(ThumbnailService.CacheKey(video.FullName)),
            string.Create(CultureInfo.InvariantCulture, $"{video.Length}-{video.LastWriteTimeUtc.Ticks}-{track}.vtt")
        );

    private async Task<bool> ExtractAsync(string fullPath, int track, string file)
    {
        var gate = limits.Subtitles;
        await gate.WaitAsync();
        try
        {
            var folder = Path.GetDirectoryName(file)!;
            Directory.CreateDirectory(folder);
            RemoveOlderVersions(folder, Path.GetFileName(file));
            var temp = file + ".tmp";
            int exitCode;
            string errors;
            await using (var output = File.Create(temp))
            {
                string[] arguments =
                [
                    "-hide_banner",
                    "-nostdin",
                    "-loglevel",
                    "error",
                    .. await ffmpeg.LibraryInputAsync(fullPath),
                    "-map",
                    $"0:s:{track.ToString(CultureInfo.InvariantCulture)}",
                    "-c:s",
                    "webvtt",
                    "-f",
                    "webvtt",
                    "pipe:1",
                ];
                (exitCode, errors) = await ffmpeg.RunAsync(arguments, Timeout, output);
            }

            if (exitCode == 0)
            {
                File.Move(temp, file, overwrite: true);
                return true;
            }

            File.Delete(temp);
            // Recorded, so that a broken track isn't read again at every opening; a changed file has other names.
            await File.WriteAllTextAsync(file + ".failed", errors.Trim());
            logger.LogWarning(
                "ffmpeg could not take subtitle track {Track} out of {File} (exit code {ExitCode}): {Errors}",
                track,
                fullPath,
                exitCode,
                errors.Trim()
            );
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            logger.LogWarning(ex, "Cannot take subtitle track {Track} out of {File}", track, fullPath);
            return false;
        }
        finally
        {
            gate.Release();
            _running.TryRemove(file, out _);
        }
    }

    /// <summary>Deletes what was kept of older versions of the video (another size or date), not of this one.</summary>
    private static void RemoveOlderVersions(string folder, string name)
    {
        var version = name[..(name.LastIndexOf('-') + 1)];
        foreach (var kept in Directory.EnumerateFiles(folder))
        {
            if (Path.GetFileName(kept).StartsWith(version, StringComparison.Ordinal))
                continue;
            try
            {
                File.Delete(kept);
            }
            catch (IOException)
            {
                // Being read: deleted next time.
            }
        }
    }
}
