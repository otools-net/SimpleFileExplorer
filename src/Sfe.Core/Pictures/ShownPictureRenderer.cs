using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// Has ffmpeg make the JPEG shown for a HEIC picture (<see cref="PictureSource"/>): its full size up to
/// <see cref="MaxSide"/> pixels on its longer side, in a turn of the thumbnails' runs (<see cref="FfmpegLimits"/>).
/// </summary>
public sealed class ShownPictureRenderer(
    Ffmpeg ffmpeg,
    FfmpegLimits limits,
    IOptionsMonitor<SfeOptions> options,
    ILogger<ShownPictureRenderer> logger
)
{
    /// <summary>The longer side of a picture shown, at most: larger ones are made smaller (a JPEG of ~3 MB).</summary>
    internal const int MaxSide = 4096;

    /// <summary>ffmpeg can make the pictures.</summary>
    public bool IsAvailable => ffmpeg.IsAvailable;

    /// <returns>The JPEG; empty when ffmpeg couldn't make it.</returns>
    /// <exception cref="TimeoutException">ffmpeg took longer than the thumbnails' time limit.</exception>
    public async Task<byte[]> RenderAsync(PictureSource picture, string label, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue.Thumbnails;
        List<string> arguments =
        [
            "-hide_banner",
            "-loglevel",
            "error",
            .. picture.Input,
            "-frames:v",
            "1",
            "-vf",
            picture.FilterChain(Scale),
            "-q:v",
            "3",
            "-f",
            "image2",
            "-c:v",
            "mjpeg",
            "pipe:1",
        ];
        var concurrency = limits.Thumbnails(settings.MaxConcurrency);
        await concurrency.WaitAsync(cancellationToken);
        try
        {
            using var output = new MemoryStream();
            var timeout = TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds));
            var (exitCode, errors) = await ffmpeg.RunAsync(
                arguments,
                timeout,
                output,
                picture.FeedAsync,
                cancellationToken
            );
            if (exitCode == 0)
                return output.ToArray();
            logger.LogDebug("ffmpeg exited with {Code} on {File}: {Error}", exitCode, label, errors);
            return [];
        }
        finally
        {
            concurrency.Release();
        }
    }

    /// <summary>
    /// The scale filter keeping the picture within <see cref="MaxSide"/> on both sides, its shape kept: applied after
    /// the turns, so on the picture as shown.
    /// </summary>
    internal const string Scale = "scale='min(4096,iw)':'min(4096,ih)':force_original_aspect_ratio=decrease";
}
