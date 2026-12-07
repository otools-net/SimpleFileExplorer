using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Pictures.Comics;
using Otools.Net.Sfe.Core.Pictures.Design;
using Otools.Net.Sfe.Core.Pictures.Office;

namespace Otools.Net.Sfe.Core.Thumbnails;

/// <summary>
/// Has ffmpeg make a thumbnail's JPEG (<see cref="ThumbnailService"/> caches it): a picture, a video's frame, or what
/// SFE takes out of a file ffmpeg doesn't read itself (<see cref="PictureDecoding"/>).
/// </summary>
public sealed class ThumbnailRenderer(
    Ffmpeg ffmpeg,
    FfmpegDecoders decoders,
    PictureDecoding pictures,
    IOptionsMonitor<SfeOptions> options,
    ILogger<ThumbnailRenderer> logger
)
{
    private ThumbnailOptions Options => options.CurrentValue.Thumbnails;

    /// <summary>
    /// The files that get a thumbnail: pictures, videos, audio files (their cover, else their waveform:
    /// <see cref="AudioThumbnails"/>), the office documents (<see cref="OfficeFormats"/>) and design files
    /// (<see cref="DesignFormats"/>) that may hold a picture of their own, and comic books (their first page:
    /// <see cref="ComicFormats"/>).
    /// </summary>
    /// <param name="kind">The file's kind, from its extension.</param>
    /// <param name="extension">With or without the leading dot.</param>
    public static bool HasThumbnail(ItemKind kind, string extension) =>
        kind is ItemKind.Video or ItemKind.Image or ItemKind.Audio
        || (kind == ItemKind.File && HoldsPicture(extension));

    private static bool HoldsPicture(string extension) =>
        OfficeFormats.IsOffice(extension) || DesignFormats.IsDesign(extension) || ComicFormats.IsComic(extension);

    /// <summary>
    /// The ffmpeg found can make the thumbnail of a file with this extension: SVG drawings need its librsvg reader
    /// (without it, nothing is cached: a later ffmpeg with one makes them).
    /// </summary>
    public async Task<bool> CanRenderAsync(string extension) =>
        !DesignFormats.IsSvg(extension) || await decoders.CanDrawSvgAsync();

    /// <summary>
    /// The thumbnail of a library file: HEIC and RAW files through what SFE takes out of them
    /// (<see cref="PictureDecoding"/>); a HEIC file SFE doesn't understand is still given to ffmpeg, which may read it
    /// (7.1 and later read HEIF files); a RAW file without preview has none; an office document through the picture
    /// it holds (<see cref="OfficeThumbnails"/>), none without one; an audio file through its cover, else its
    /// waveform.
    /// </summary>
    /// <returns>The JPEG; empty when there is none.</returns>
    public async Task<byte[]> RenderLibraryFileAsync(string source, ItemKind kind, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(source);
        if (pictures.Open(source) is { } picture)
            return await RenderAsync([], source, new Render(null, picture), cancellationToken);
        if (PictureFormats.IsRaw(extension) || kind == ItemKind.File)
            return [];
        var input = await ffmpeg.LibraryInputAsync(source);
        return kind == ItemKind.Audio
            ? await RenderAudioAsync(input, source, cancellationToken)
            : await RenderFrameAsync(input, source, kind, cancellationToken);
    }

    /// <summary>
    /// The picture attached to an audio file (its cover), else its waveform. A waveform reads the whole file: one that
    /// takes longer than the time limit (a long recording on a slow server) is given none, cached as such, so that
    /// each listing doesn't decode it again.
    /// </summary>
    private async Task<byte[]> RenderAudioAsync(
        IReadOnlyList<string> input,
        string source,
        CancellationToken cancellationToken
    )
    {
        var cover = await RunAsync(AudioThumbnails.Cover(input, Options.Width), source, null, cancellationToken);
        if (cover.Length > 0)
            return cover;
        try
        {
            var waveform = AudioThumbnails.Waveform(input, Options.Width);
            return await RunAsync(waveform, source, null, cancellationToken);
        }
        catch (TimeoutException ex)
        {
            logger.LogInformation(ex, "The waveform of {File} took too long: it has no thumbnail", source);
            return [];
        }
    }

    /// <summary>A picture, or a video's frame at <c>VideoSeekSeconds</c> (else its first), as JPEG.</summary>
    public async Task<byte[]> RenderFrameAsync(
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
        return await RunAsync(arguments, source, render.Picture?.FeedAsync, cancellationToken);
    }

    /// <summary>Runs ffmpeg within the thumbnails' time limit; its JPEG, or empty when it failed.</summary>
    private async Task<byte[]> RunAsync(
        IReadOnlyList<string> arguments,
        string source,
        Func<Stream, CancellationToken, Task>? feed,
        CancellationToken cancellationToken
    )
    {
        using var output = new MemoryStream();
        var (exitCode, errors) = await ffmpeg.RunAsync(
            arguments,
            TimeSpan.FromSeconds(Math.Max(1, Options.TimeoutSeconds)),
            output,
            feed,
            cancellationToken
        );
        if (exitCode != 0)
        {
            logger.LogDebug("ffmpeg exited with {Code} on {File}: {Error}", exitCode, source, errors);
            return [];
        }

        return output.ToArray();
    }
}
