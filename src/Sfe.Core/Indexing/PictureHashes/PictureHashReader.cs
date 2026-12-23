using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Indexing.PictureHashes;

/// <summary>
/// Hashes thumbnails (<see cref="PictureHash"/>): ffmpeg reads a batch of them on its standard input, one JPEG after
/// the other (<c>image2pipe</c>), and writes each shrunk to 9×8 grey pixels: one ffmpeg run for a whole batch, in a
/// turn of the thumbnails' runs (<see cref="FfmpegLimits"/>). Only SFE's own cached thumbnails are given.
/// </summary>
public sealed class PictureHashReader(
    Ffmpeg ffmpeg,
    FfmpegLimits limits,
    IOptionsMonitor<SfeOptions> options,
    ILogger<PictureHashReader> logger
)
{
    /// <summary>A thumbnail bigger than this is no thumbnail of SFE's: it isn't read.</summary>
    internal const int MaxThumbnailBytes = 4 * 1024 * 1024;

    /// <summary>The hash of each thumbnail, in order; null where it is flat or couldn't be read.</summary>
    /// <param name="thumbnails">Paths of cached thumbnails (JPEG).</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public async Task<long?[]> HashAsync(IReadOnlyList<string> thumbnails, CancellationToken cancellationToken)
    {
        var pictures = new List<byte[]>(thumbnails.Count);
        foreach (var path in thumbnails)
            pictures.Add(await ReadThumbnailAsync(path, cancellationToken));
        var hashes = new long?[thumbnails.Count];
        await HashAllAsync(pictures, 0, hashes, cancellationToken);
        return hashes;
    }

    private static async Task<byte[]> ReadThumbnailAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length is > 0 and <= MaxThumbnailBytes
                ? await File.ReadAllBytesAsync(path, cancellationToken)
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Hashes <paramref name="pictures"/> into <paramref name="hashes"/> from <paramref name="first"/> on. When ffmpeg
    /// doesn't give one picture per JPEG (a damaged one is skipped), each half is read again apart, down to single
    /// pictures: a bad thumbnail costs its own hash only.
    /// </summary>
    private async Task HashAllAsync(
        List<byte[]> pictures,
        int first,
        long?[] hashes,
        CancellationToken cancellationToken
    )
    {
        var readable = pictures.Where(p => p.Length > 0).ToList();
        if (readable.Count == 0)
            return;
        var grey = await ShrinkAsync(readable, cancellationToken);
        if (grey is not null)
        {
            var next = 0;
            for (var i = 0; i < pictures.Count; i++)
            {
                if (pictures[i].Length > 0)
                    hashes[first + i] = PictureHash.FromGrey(grey.AsSpan(next++ * DifferenceHash.PictureBytes));
            }

            return;
        }

        if (pictures.Count == 1)
            return;
        var half = pictures.Count / 2;
        await HashAllAsync(pictures[..half], first, hashes, cancellationToken);
        await HashAllAsync(pictures[half..], first + half, hashes, cancellationToken);
    }

    /// <summary>
    /// The 9×8 grey pixels of each picture, one after the other; null when ffmpeg failed or gave fewer.
    /// </summary>
    private async Task<byte[]?> ShrinkAsync(List<byte[]> pictures, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue.Thumbnails;
        var gate = limits.Thumbnails(settings.MaxConcurrency);
        await gate.WaitAsync(cancellationToken);
        try
        {
            using var output = new MemoryStream();
            var (exitCode, errors) = await ffmpeg.RunAsync(
                Arguments,
                TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds)),
                output,
                (stdin, token) => FeedAsync(stdin, pictures, token),
                cancellationToken
            );
            var expected = pictures.Count * DifferenceHash.PictureBytes;
            if (exitCode == 0 && output.Length == expected)
                return output.ToArray();
            logger.LogDebug(
                "ffmpeg gave {Bytes} bytes for {Count} thumbnails (exit {Code}): {Errors}",
                output.Length,
                pictures.Count,
                exitCode,
                errors
            );
            return null;
        }
        catch (TimeoutException ex)
        {
            logger.LogDebug(ex, "ffmpeg timed out hashing {Count} thumbnails", pictures.Count);
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task FeedAsync(Stream stdin, List<byte[]> pictures, CancellationToken cancellationToken)
    {
        foreach (var picture in pictures)
            await stdin.WriteAsync(picture, cancellationToken);
    }

    /// <summary>
    /// JPEGs one after the other on the standard input, each shrunk by area (every pixel counts, as an average) to 9×8
    /// grey pixels on the standard output. The filters follow each picture's size.
    /// </summary>
    internal static IReadOnlyList<string> Arguments { get; } =
    [
        "-hide_banner",
        "-loglevel",
        "error",
        "-protocol_whitelist",
        "pipe",
        "-f",
        "image2pipe",
        "-c:v",
        "mjpeg",
        "-i",
        "pipe:0",
        "-vf",
        $"scale={DifferenceHash.PixelWidth}:{DifferenceHash.PixelHeight}:flags=area,format=gray",
        "-f",
        "rawvideo",
        "-pix_fmt",
        "gray",
        "pipe:1",
    ];
}
