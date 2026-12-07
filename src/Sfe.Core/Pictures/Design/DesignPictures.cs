using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The picture of a design file (<see cref="DesignFormats"/>) as ffmpeg's input: a Photoshop document's composite
/// (else its thumbnail), the preview an Illustrator or EPS file carries, an SVG drawing cleaned to be drawn. ffmpeg
/// never opens the file: SFE writes what it took out of it to ffmpeg's standard input.
/// </summary>
internal static class DesignPictures
{
    /// <summary>
    /// Bytes read at most to find a Photoshop document's sections (its layers are skipped by seeking).
    /// </summary>
    private const long MaxPhotoshopHeaderBytes = 64L << 20;

    /// <summary>Bytes of an Illustrator file looked through for its XMP thumbnail (written near its start).</summary>
    private const long MaxIllustratorScan = 16L << 20;

    /// <summary>
    /// Bytes read at most from an Illustrator or EPS file: a TIFF preview, or the text looked through.
    /// </summary>
    private const long MaxPreviewBytes = 96L << 20;

    /// <summary>Longest finding the picture may take (drawing it is ffmpeg's, within the thumbnails' limit).</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>The picture of <paramref name="fullPath"/>; null when it has none SFE can show.</summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public static PictureSource? Open(string fullPath)
    {
        var extension = Path.GetExtension(fullPath);
        using var file = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 64 << 10
        );
        var deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
        try
        {
            if (DesignFormats.IsPhotoshop(extension))
                return OpenPhotoshop(new BoundedReadStream(file, MaxPhotoshopHeaderBytes, deadline), fullPath);
            if (DesignFormats.IsSvg(extension))
                return OpenSvg(file);
            var bounded = new BoundedReadStream(file, MaxPreviewBytes, deadline);
            if (DesignFormats.IsEps(extension))
                return EpsPreviews.Find(bounded);
            return DesignFormats.IsIllustrator(extension) ? OpenIllustrator(bounded) : null;
        }
        catch (Exception ex) when (ex is FormatException or EndOfStreamException or PhotoReadLimitException)
        {
            return null;
        }
    }

    private static PictureSource? OpenPhotoshop(Stream file, string fullPath)
    {
        if (PsdDocument.Read(file, fullPath) is not { } document)
            return null;
        if (document.Composite is { } composite)
        {
            var size = composite.Size;
            return new PictureSource(
                PictureSource.PipeInput(
                    "rawvideo",
                    "-pix_fmt",
                    composite.PixelFormat,
                    "-video_size",
                    $"{size.Width}x{size.Height}"
                ),
                [],
                composite.WriteAsync,
                composite.Shown
            );
        }

        return document.Resources.Thumbnail is { } thumbnail ? PictureSource.Of(thumbnail, "jpeg_pipe") : null;
    }

    /// <summary>
    /// An Illustrator file's XMP thumbnail (PDF-compatible files, and PostScript ones written by Illustrator 10 and
    /// later); an older one written as EPS may have an EPS preview.
    /// </summary>
    private static PictureSource? OpenIllustrator(Stream file)
    {
        if (XmpThumbnails.Find(file, MaxIllustratorScan) is { } jpeg)
            return PictureSource.Of(jpeg, "jpeg_pipe");
        file.Position = 0;
        return EpsPreviews.Find(file);
    }

    private static PictureSource? OpenSvg(FileStream file)
    {
        if (file.Length > SvgCleaner.MaxFileBytes)
            return null;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return SvgCleaner.Clean(bytes)?.Source();
    }
}
