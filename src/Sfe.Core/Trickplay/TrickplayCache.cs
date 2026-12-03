using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>
/// The trickplay cache of <see cref="TrickplayService"/>: where a video's trickplay is, what its <c>info.json</c>
/// says, whether it is still current, and its fingerprint.
/// </summary>
/// <param name="options">The settings: where the cache is.</param>
/// <param name="logger">The service's: its log lines keep their category.</param>
public sealed class TrickplayCache(IOptionsMonitor<SfeOptions> options, ILogger<TrickplayService> logger)
{
    internal const string InfoFile = "info.json";
    internal const string FingerprintFile = "fingerprint.bin";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Folder of a video's trickplay: <c>info.json</c>, the sheets and the fingerprint.</summary>
    public string GetCacheFolder(string sourceFullPath) =>
        Path.Combine(
            options.CurrentValue.Thumbnails.CacheDirectory,
            TrickplayService.FolderName,
            ThumbnailService.ShardedPath(ThumbnailService.CacheKey(sourceFullPath))
        );

    /// <summary>
    /// Fingerprint of the video at <paramref name="sourceFullPath"/>, as it is now, from its trickplay; null when it
    /// has none (no trickplay yet, made of an older version of the file, or the fingerprint could not be made).
    /// </summary>
    public VideoFingerprint? GetFingerprint(string sourceFullPath)
    {
        var video = new FileInfo(sourceFullPath);
        var folder = GetCacheFolder(sourceFullPath);
        if (!video.Exists || ReadInfo(folder) is not { Manifest: { } manifest } info || !SameSource(info, video))
            return null;
        return
            VideoFingerprint.Read(Path.Combine(folder, FingerprintFile), manifest.Interval)
                is { Count: > 0 } fingerprint
            ? fingerprint
            : null;
    }

    /// <summary>Contents of <c>info.json</c>; <see cref="Manifest"/> is null when generation failed.</summary>
    internal sealed record StoredInfo(long SourceSize, long SourceModified, string Key, TrickplayManifest? Manifest);

    internal static StoredInfo? ReadInfo(string folder)
    {
        try
        {
            // Shared for deletes: a reader doesn't stop new trickplay from replacing this one.
            using var stream = new FileStream(
                Path.Combine(folder, InfoFile),
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete
            );
            return JsonSerializer.Deserialize<StoredInfo>(stream, Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal static void WriteInfo(string folder, StoredInfo info)
    {
        var path = Path.Combine(folder, InfoFile);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(info, Json));
        File.Move(temp, path, overwrite: true);
    }

    internal static bool SameSource(StoredInfo info, FileInfo video) =>
        info.SourceSize == video.Length && info.SourceModified == video.LastWriteTimeUtc.Ticks;

    internal static bool IsFresh(StoredInfo? info, FileInfo video, TrickplayOptions settings) =>
        info is not null
        && SameSource(info, video)
        && info.Key == (info.Manifest is null ? FailureKey(settings) : ImageKey(settings));

    /// <summary>Settings that change the pictures: trickplay made with other values is made again.</summary>
    internal static string ImageKey(TrickplayOptions s) =>
        $"{s.IntervalSeconds}|{s.Width}|{s.Columns}|{s.Rows}|{s.KeyFramesOnly}";

    /// <summary>
    /// A failed video is tried again when any setting that could help changes (e.g. a longer time limit).
    /// </summary>
    internal static string FailureKey(TrickplayOptions s) => $"{ImageKey(s)}|{s.TimeoutMinutes}";

    internal static void DeleteFolder(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    internal void TryDeleteFolder(string folder)
    {
        try
        {
            DeleteFolder(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Cannot delete {Folder}", folder);
        }
    }
}
