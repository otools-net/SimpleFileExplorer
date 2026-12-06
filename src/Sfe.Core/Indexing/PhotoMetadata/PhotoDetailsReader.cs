using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Jpeg;
using MetadataExtractor.Formats.Photoshop;
using MetadataExtractor.Formats.Xmp;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Library;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// Reads the <see cref="PhotoDetails"/> of a picture or video from its metadata, with MetadataExtractor: the
/// segments before a JPEG's picture data, the boxes of a QuickTime, MP4 or HEIF file (the frames are skipped, never
/// read), the IFDs of a TIFF or RAW file. A read is bounded (<see cref="MaxBytes"/>, <see cref="Timeout"/>): a
/// malformed file can't stall a scan (agents/docs/features/photo-details.md).
/// </summary>
public sealed class PhotoDetailsReader(ILogger<PhotoDetailsReader> logger)
{
    /// <summary>
    /// What this reader knows how to read, stored with each file's details (<c>Files.DetailsVersion</c>): raised when
    /// it learns something new, so that the "Read photo details" task reads the files again.
    /// </summary>
    public const int Version = 1;

    /// <summary>Most bytes read from one file: metadata is a few kilobytes, a movie's index a few megabytes.</summary>
    internal long MaxBytes { get; init; } = 16L << 20;

    /// <summary>Longest a read may take; a file on a slow network drive gives up then, and is not read again.</summary>
    internal TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The blocks of a JPEG read: EXIF, XMP and IPTC (in Photoshop's block); not the picture's tables.
    /// </summary>
    private static readonly IJpegSegmentMetadataReader[] JpegReaders =
    [
        new ExifReader(),
        new XmpReader(),
        new PhotoshopReader(),
    ];

    /// <summary>The time zone a video's UTC date is shown in, the file not saying where it was taken.</summary>
    internal TimeZoneInfo Zone { get; init; } = TimeZoneInfo.Local;

    /// <summary>Files of this kind may hold photo details: pictures and videos.</summary>
    public static bool Reads(ItemKind kind) => kind is ItemKind.Image or ItemKind.Video;

    /// <returns>
    /// The details, <see cref="PhotoDetails.None"/> for a file that has none or can't be understood (not read again
    /// until it changes); null when it can't be read now (locked, gone, a disk error), to try again later.
    /// </returns>
    public PhotoDetails? Read(string fullPath)
    {
        FileStream file;
        try
        {
            file = Open(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(ex, "Cannot open {File} to read its photo details", fullPath);
            return null;
        }

        using (file)
            return TryParse(file, fullPath);
    }

    /// <summary>The details of the metadata in <paramref name="stream"/> (positioned at the file's start).</summary>
    internal PhotoDetails Parse(Stream stream)
    {
        var directories = ReadDirectories(stream);
        var details = new PhotoDetailsBuilder();
        ExifTags.Add(directories, details);
        XmpTags.Add(directories, details);
        IptcTags.Add(directories, details);
        ExifTags.AddDigitized(directories, details);
        QuickTimeTags.Add(directories, Zone, details);
        return details.Build();
    }

    /// <summary>
    /// <see cref="Parse"/> within the bounds; a file MetadataExtractor can't understand, or that goes past them, has no
    /// details. Any exception is caught: a malformed file must not stop a scan. A disk failing in the middle of a read
    /// can't be told from a file cut short (MetadataExtractor throws a plain IOException for both): the file counts
    /// as read, and is read again when it changes.
    /// </summary>
    private PhotoDetails TryParse(Stream file, string fullPath)
    {
        var bounded = new BoundedReadStream(file, MaxBytes, Environment.TickCount64 + (long)Timeout.TotalMilliseconds);
        try
        {
            return Parse(bounded);
        }
        catch (PhotoReadLimitException ex)
        {
            logger.LogInformation("Stopped reading the photo details of {File}: {Reason}", fullPath, ex.Message);
            return PhotoDetails.None;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "No photo details understood in {File}", fullPath);
            return PhotoDetails.None;
        }
    }

    private static IReadOnlyList<MetadataDirectory> ReadDirectories(Stream stream)
    {
        Span<byte> start = stackalloc byte[3];
        var read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        var isJpeg = read == 3 && start[0] == 0xFF && start[1] == 0xD8 && start[2] == 0xFF;
        return isJpeg ? JpegMetadataReader.ReadMetadata(stream, JpegReaders) : ImageMetadataReader.ReadMetadata(stream);
    }

    private static FileStream Open(string fullPath) =>
        new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 16 << 10);
}
