using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// Gives a RAW file's JPEG preview the orientation of the RAW file, so that browsers show it the right way up: its own
/// EXIF blocks (APP1 "Exif") are taken out, and one holding only the orientation is put first. Nothing is decoded.
/// </summary>
internal static class JpegOrientation
{
    private static ReadOnlySpan<byte> ExifHeader => "Exif\0\0"u8;

    /// <summary>
    /// <paramref name="jpeg"/> without its EXIF blocks, with an orientation block when <paramref name="orientation"/>
    /// is 2 to 8 (none for 1, upright).
    /// </summary>
    /// <exception cref="FormatException">The bytes are not a JPEG whose segments can be walked.</exception>
    public static byte[] Apply(ReadOnlySpan<byte> jpeg, int orientation)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
            throw new FormatException("Not a JPEG.");
        using var output = new MemoryStream(jpeg.Length + 64);
        output.Write(jpeg[..2]);
        if (orientation is >= 2 and <= 8)
            output.Write(OrientationSegment(orientation));
        var at = 2;
        while (true)
        {
            if (jpeg.Length - at < 4 || jpeg[at] != 0xFF)
                throw new FormatException("A JPEG segment is cut short.");
            var marker = jpeg[at + 1];
            // From the scan on, the rest is copied as it is.
            if (marker is 0xDA or 0xD9)
                break;
            var end = at + 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg[(at + 2)..]);
            if (end > jpeg.Length)
                throw new FormatException("A JPEG segment goes past the end.");
            if (!IsExif(jpeg[at..end]))
                output.Write(jpeg[at..end]);
            at = end;
        }

        output.Write(jpeg[at..]);
        return output.ToArray();
    }

    /// <summary>
    /// The orientation in the EXIF block among the first segments of a JPEG (<paramref name="head"/>); 1 when it has
    /// none.
    /// </summary>
    public static int Read(ReadOnlySpan<byte> head)
    {
        var at = 2;
        while (head.Length - at >= 4 && head[at] == 0xFF && head[at + 1] is not (0xDA or 0xD9))
        {
            var end = at + 2 + BinaryPrimitives.ReadUInt16BigEndian(head[(at + 2)..]);
            if (end > head.Length)
                break;
            if (IsExif(head[at..end]))
            {
                var orientation = Indexing.MediaDimensions.ExifOrientation(head[(at + 4 + ExifHeader.Length)..end]);
                return orientation is >= 1 and <= 8 ? orientation : 1;
            }

            at = end;
        }

        return 1;
    }

    private static bool IsExif(ReadOnlySpan<byte> segment) =>
        segment[1] == 0xE1
        && segment.Length >= 4 + ExifHeader.Length
        && segment.Slice(4, ExifHeader.Length).SequenceEqual(ExifHeader);

    /// <summary>APP1 "Exif" with a big-endian TIFF block whose IFD0 holds the orientation tag (0x0112) alone.</summary>
    private static byte[] OrientationSegment(int orientation)
    {
        byte[] tiff =
        [
            .. "MM"u8,
            0,
            42,
            0,
            0,
            0,
            8,
            0,
            1,
            0x01,
            0x12,
            0,
            3,
            0,
            0,
            0,
            1,
            0,
            (byte)orientation,
            0,
            0,
            0,
            0,
            0,
            0,
        ];
        var length = 2 + ExifHeader.Length + tiff.Length;
        return [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. ExifHeader, .. tiff];
    }
}
