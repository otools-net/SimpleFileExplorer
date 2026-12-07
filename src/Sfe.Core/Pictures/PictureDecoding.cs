using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Pictures.Comics;
using Otools.Net.Sfe.Core.Pictures.Design;
using Otools.Net.Sfe.Core.Pictures.Heif;
using Otools.Net.Sfe.Core.Pictures.Office;
using Otools.Net.Sfe.Core.Pictures.Raw;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// How SFE gets a picture out of a HEIC or RAW file (<see cref="PictureFormats"/>): as ffmpeg's input for thumbnails
/// and the pictures shown in the viewer, and its size for the index. HEIC: the HEVC pictures of the file's primary
/// item (<see cref="HeifReader"/>); RAW: the camera's JPEG preview (<see cref="RawPreviews"/>).
/// </summary>
public sealed class PictureDecoding(RawPreviews raws, ILogger<PictureDecoding> logger)
{
    /// <summary>
    /// Bytes read at most to find a HEIF file's pictures (its meta box; the pictures are read later).
    /// </summary>
    private const long MaxHeifMetadataBytes = HeifReader.MaxMetaBytes + (1L << 20);

    /// <summary>Longest finding them may take.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>The RAW previews' reader (the viewer's pictures are their JPEGs, turned).</summary>
    public RawPreviews Raws => raws;

    /// <summary>
    /// The picture of a HEIC or RAW file, the thumbnail an office document holds (<see cref="OfficeThumbnails"/>), or
    /// the picture of a design file (<see cref="DesignPictures"/>), or a comic book's cover
    /// (<see cref="ComicCovers"/>), as ffmpeg's input; null when the file is none of them, or not one SFE can show
    /// (malformed, a picture coded otherwise, a RAW file without a JPEG preview, a document without a JPEG or PNG
    /// thumbnail).
    /// </summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public PictureSource? Open(string fullPath)
    {
        var extension = Path.GetExtension(fullPath);
        if (OfficeFormats.IsOffice(extension))
            return OfficeThumbnails.Find(fullPath)?.Source();
        if (DesignFormats.IsDesign(extension))
            return DesignPictures.Open(fullPath);
        if (ComicFormats.IsComic(extension))
            return ComicCovers.Find(fullPath);
        if (PictureFormats.IsHeif(extension))
            return OpenHeif(fullPath);
        if (!PictureFormats.IsRaw(extension) || raws.Find(fullPath) is not { } preview)
            return null;
        return new PictureSource(
            PictureSource.PipeInput("jpeg_pipe"),
            preview.Turns,
            async (input, cancellationToken) =>
            {
                // Without the preview's own EXIF: ffmpeg versions differ in whether they follow it; the filters turn.
                if (raws.Read(fullPath, preview) is { } jpeg)
                    await input.WriteAsync(JpegOrientation.Apply(jpeg, 1), cancellationToken);
            },
            preview.Shown
        );
    }

    /// <summary>
    /// The size as shown of a HEIC or RAW file, for the index; <see cref="PixelSize.Unknown"/> when it can't be
    /// shown; null when the file is neither.
    /// </summary>
    /// <exception cref="IOException">The file can't be opened now.</exception>
    public PixelSize? ReadSize(string fullPath)
    {
        if (!PictureFormats.IsConverted(Path.GetExtension(fullPath)))
            return null;
        return Open(fullPath)?.Shown ?? PixelSize.Unknown;
    }

    private PictureSource? OpenHeif(string fullPath)
    {
        if (ReadHeif(fullPath) is not { } picture)
            return null;
        return new PictureSource(
            PictureSource.PipeInput("hevc"),
            picture.Filters,
            async (input, cancellationToken) =>
            {
                await using var file = OpenFile(fullPath);
                await HeifBitstream.WriteAsync(file, picture, input, cancellationToken);
            },
            picture.Shown
        );
    }

    private HeifPicture? ReadHeif(string fullPath)
    {
        using var file = OpenFile(fullPath);
        var deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
        try
        {
            return HeifReader.Read(new BoundedReadStream(file, MaxHeifMetadataBytes, deadline));
        }
        catch (Exception ex) when (ex is FormatException or EndOfStreamException or PhotoReadLimitException)
        {
            logger.LogDebug(ex, "No picture understood in {File}", fullPath);
            return null;
        }
    }

    private static FileStream OpenFile(string fullPath) =>
        new(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 16 << 10,
            useAsync: true
        );
}
