using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>
/// Makes the trickplay of one video with ffmpeg (frames, sheets, fingerprint) into <see cref="TrickplayCache"/>, or
/// records why it could not.
/// </summary>
/// <param name="ffmpeg">Runs ffmpeg.</param>
/// <param name="cache">Where the trickplay goes.</param>
/// <param name="logger">The service's: its log lines keep their category.</param>
public sealed class TrickplayGenerator(Ffmpeg ffmpeg, TrickplayCache cache, ILogger<TrickplayService> logger)
{
    /// <summary>ffmpeg was found.</summary>
    public bool IsAvailable => ffmpeg.IsAvailable;

    /// <summary>
    /// Two ffmpeg runs: the frames, as separate pictures (their number is only known once they are out), then the
    /// sheets. Built in a temporary folder that replaces the previous trickplay when complete.
    /// </summary>
    /// <returns>null when the trickplay was made, otherwise why not.</returns>
    internal async Task<string?> GenerateAsync(
        FileInfo video,
        string folder,
        TrickplayOptions settings,
        CancellationToken cancellationToken
    )
    {
        var temp = folder + ".tmp";
        var frames = Path.Combine(temp, "frames");
        var timeout = TimeSpan.FromMinutes(Math.Max(1, settings.TimeoutMinutes));
        try
        {
            TrickplayCache.DeleteFolder(temp);
            Directory.CreateDirectory(frames);

            var input = await ffmpeg.LibraryInputAsync(video.FullName);
            var extract = TrickplayArguments.Extract(settings, input, frames);
            var (exitCode, errors) = await ffmpeg.RunAsync(extract, timeout, cancellationToken: cancellationToken);
            var pictures = Directory.GetFiles(frames, "*.jpg");
            if (pictures.Length == 0 || JpegSize(pictures[0]) is not var (tileWidth, tileHeight))
                return Fail(video, folder, settings, $"ffmpeg exited with {exitCode}: {errors.Trim()}");

            var tile = TrickplayArguments.Tile(settings, frames, temp);
            (exitCode, errors) = await ffmpeg.RunAsync(tile, timeout, cancellationToken: cancellationToken);
            var sheets = (pictures.Length + settings.Columns * settings.Rows - 1) / (settings.Columns * settings.Rows);
            if (exitCode != 0 || !File.Exists(Path.Combine(temp, $"{sheets - 1}.jpg")))
                return Fail(video, folder, settings, $"ffmpeg could not tile the frames ({exitCode}): {errors.Trim()}");

            TrickplayCache.DeleteFolder(frames);
            var manifest = new TrickplayManifest(
                settings.IntervalSeconds,
                pictures.Length,
                settings.Columns,
                settings.Rows,
                tileWidth,
                tileHeight,
                sheets,
                DateTime.UtcNow.Ticks
            );
            return await StoreAsync(video, folder, settings, manifest, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            cache.TryDeleteFolder(temp);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Trickplay generation failed for {File}", video.FullName);
            return Fail(video, folder, settings, ex.Message);
        }
    }

    /// <summary>
    /// Adds the fingerprint and <c>info.json</c> to the trickplay made in <c><paramref name="folder"/>.tmp</c>, and
    /// puts it in place of <paramref name="folder"/>.
    /// </summary>
    /// <returns>null when done, otherwise why not.</returns>
    private async Task<string?> StoreAsync(
        FileInfo video,
        string folder,
        TrickplayOptions settings,
        TrickplayManifest manifest,
        CancellationToken cancellationToken
    )
    {
        var temp = folder + ".tmp";
        // A failure only costs the fingerprint: the trickplay is fine for the player.
        await TryFingerprintAsync(temp, manifest, settings, cancellationToken);
        TrickplayCache.WriteInfo(
            temp,
            new TrickplayCache.StoredInfo(
                video.Length,
                video.LastWriteTimeUtc.Ticks,
                TrickplayCache.ImageKey(settings),
                manifest
            )
        );
        if (await ReplaceAsync(temp, folder, cancellationToken) is { } cacheError)
        {
            // The cache's fault, not the video's: not remembered, the next request or pass tries again.
            logger.LogWarning(cacheError, "Cannot replace the trickplay of {File}", video.FullName);
            cache.TryDeleteFolder(temp);
            return cacheError.Message;
        }

        logger.LogDebug(
            "Trickplay of {File}: {Count} frames on {Sheets} sheets",
            video.FullName,
            manifest.Count,
            manifest.Sheets
        );
        return null;
    }

    /// <summary>
    /// Records that no trickplay could be made of <paramref name="video"/>, so that the next passes skip it until it
    /// or the settings change.
    /// </summary>
    /// <returns><paramref name="reason"/>.</returns>
    private string Fail(FileInfo video, string folder, TrickplayOptions settings, string reason)
    {
        logger.LogInformation("No trickplay for {File}: {Reason}", video.FullName, reason);
        cache.TryDeleteFolder(folder + ".tmp");
        try
        {
            // Remembered, so that the next passes skip the file until it or the settings change.
            Directory.CreateDirectory(folder);
            foreach (var sheet in Directory.EnumerateFiles(folder, "*.jpg"))
                File.Delete(sheet);
            TrickplayCache.WriteInfo(
                folder,
                new TrickplayCache.StoredInfo(
                    video.Length,
                    video.LastWriteTimeUtc.Ticks,
                    TrickplayCache.FailureKey(settings),
                    null
                )
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Cannot record the trickplay failure of {File}", video.FullName);
        }

        return reason;
    }

    /// <summary>Waits between attempts to put new trickplay in place of the old one; the last one gives up.</summary>
    private static readonly TimeSpan[] ReplaceDelays =
    [
        TimeSpan.FromMilliseconds(50),
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(250),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
    ];

    /// <summary>
    /// Puts <paramref name="temp"/> in place of <paramref name="folder"/>. On Windows a file of either one held open a
    /// moment (a sheet being served, an antivirus scanning the new pictures) makes the delete or the move fail: tried
    /// again a few times.
    /// </summary>
    /// <returns>null when done, otherwise the last error.</returns>
    private static async Task<Exception?> ReplaceAsync(string temp, string folder, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                TrickplayCache.DeleteFolder(folder);
                Directory.Move(temp, folder);
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == ReplaceDelays.Length)
                    return ex;
                await Task.Delay(ReplaceDelays[attempt], cancellationToken);
            }
        }
    }

    /// <summary>
    /// Writes <c>fingerprint.bin</c> into <paramref name="folder"/> from its sheets: ffmpeg cuts them back into frames
    /// (<c>untile</c>) and shrinks each one to the 9×8 grey pixels of <see cref="VideoFingerprint"/>. Cheap next to
    /// the trickplay itself: only a few JPEG sheets are decoded. A failure only costs the fingerprint: the video is
    /// left out of similar-video comparisons until its trickplay is made again.
    /// </summary>
    private async Task TryFingerprintAsync(
        string folder,
        TrickplayManifest manifest,
        TrickplayOptions settings,
        CancellationToken cancellationToken
    )
    {
        var path = Path.Combine(folder, TrickplayCache.FingerprintFile);
        string error;
        try
        {
            var arguments = TrickplayArguments.Fingerprint(folder, manifest);
            using var output = new MemoryStream();
            var (exitCode, errors) = await ffmpeg.RunAsync(
                arguments,
                TimeSpan.FromMinutes(Math.Max(1, settings.TimeoutMinutes)),
                output,
                cancellationToken
            );
            if (exitCode == 0 && output.Length == (long)manifest.Count * VideoFingerprint.FrameBytes)
            {
                VideoFingerprint
                    .FromGreyFrames(manifest.Interval, output.GetBuffer().AsSpan(0, (int)output.Length), manifest.Count)
                    .Write(path);
                return;
            }

            error =
                $"ffmpeg could not read the frames back ({exitCode}, {output.Length / VideoFingerprint.FrameBytes} of "
                + $"{manifest.Count}): {errors.Trim()}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
        }

        logger.LogWarning("No fingerprint for the trickplay in {Folder}: {Reason}", folder, error);
    }

    /// <summary>Width and height of a JPEG image, from its start-of-frame segment.</summary>
    internal static (int Width, int Height)? JpegSize(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.ReadByte() != 0xFF || stream.ReadByte() != 0xD8)
            return null;

        while (true)
        {
            int marker;
            do
            {
                marker = stream.ReadByte();
            } while (marker == 0xFF);

            if (marker < 0)
                return null;

            // Markers without a length.
            if (marker is 0x01 or (>= 0xD0 and <= 0xD9))
                continue;

            var length = (stream.ReadByte() << 8) | stream.ReadByte();
            // SOF0-SOF15, except DHT (C4), JPG (C8) and DAC (CC).
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                stream.ReadByte(); // precision
                var height = (stream.ReadByte() << 8) | stream.ReadByte();
                var width = (stream.ReadByte() << 8) | stream.ReadByte();
                return width > 0 && height > 0 ? (width, height) : null;
            }

            if (length < 2)
                return null;
            stream.Seek(length - 2, SeekOrigin.Current);

            // Each segment is followed by the 0xFF of the next marker.
            if (stream.ReadByte() != 0xFF)
                return null;
        }
    }
}
