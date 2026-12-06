using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Tiff;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// The JPEG previews of a TIFF-based RAW file (Canon CR2, Nikon NEF, Sony ARW, Adobe DNG), from the offsets its IFDs
/// give, read by MetadataExtractor: <c>JPEGInterchangeFormat</c> and its length (0x201, 0x202), or the single strip
/// of an IFD whose compression is JPEG (6 or 7, <c>StripOffsets</c> 0x111 and <c>StripByteCounts</c> 0x117). Offsets in
/// these files count from the file's start, where the TIFF header is.
/// </summary>
internal static class TiffPreviews
{
    private const int TagCompression = 0x0103;
    private const int TagStripOffsets = 0x0111;
    private const int TagOrientation = 0x0112;
    private const int TagStripByteCounts = 0x0117;
    private const int TagJpegOffset = 0x0201;
    private const int TagJpegLength = 0x0202;

    /// <summary>The places of the JPEGs the file's IFDs point to, and the file's orientation.</summary>
    public static (List<(long Offset, long Length)> Places, int Orientation) Find(Stream stream)
    {
        var directories = TiffMetadataReader.ReadMetadata(stream);
        var places = new List<(long, long)>();
        foreach (var directory in directories.OfType<ExifDirectoryBase>())
        {
            if (
                directory.TryGetInt64(TagJpegOffset, out var offset)
                && directory.TryGetInt64(TagJpegLength, out var length)
            )
                places.Add((offset, length));
            if (
                IsJpegStrip(directory)
                && Single(directory, TagStripOffsets) is { } strip
                && Single(directory, TagStripByteCounts) is { } bytes
            )
            {
                places.Add((strip, bytes));
            }
        }

        var orientation =
            directories.OfType<ExifIfd0Directory>().FirstOrDefault() is { } ifd0
            && ifd0.TryGetInt32(TagOrientation, out var value)
                ? value
                : 1;
        return (places, orientation);
    }

    private static bool IsJpegStrip(MetadataDirectory directory) =>
        directory.TryGetInt32(TagCompression, out var compression) && compression is 6 or 7;

    /// <summary>The tag's value when it holds one number (a picture in one strip); null for several or none.</summary>
    private static long? Single(MetadataDirectory directory, int tag) =>
        directory.GetObject(tag) switch
        {
            Array { Length: 1 } array => Convert.ToInt64(
                array.GetValue(0),
                System.Globalization.CultureInfo.InvariantCulture
            ),
            Array => null,
            IConvertible value => value.ToInt64(System.Globalization.CultureInfo.InvariantCulture),
            _ => null,
        };
}
