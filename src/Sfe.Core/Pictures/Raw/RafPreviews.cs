using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// The JPEG preview of a Fujifilm RAF file: its header (<c>FUJIFILMCCD-RAW</c>) gives the JPEG's offset and length,
/// big-endian, at bytes 84 and 88. The orientation is in the JPEG's own EXIF block.
/// </summary>
internal static class RafPreviews
{
    private const int HeaderLength = 92;

    private static ReadOnlySpan<byte> Magic => "FUJIFILMCCD-RAW"u8;

    /// <summary>Where the JPEG is; null when the file is not a RAF file.</summary>
    public static (long Offset, long Length)? Find(Stream stream)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        stream.Position = 0;
        if (stream.ReadAtLeast(header, HeaderLength, throwOnEndOfStream: false) < HeaderLength)
            return null;
        if (!header[..Magic.Length].SequenceEqual(Magic))
            return null;
        return (BinaryPrimitives.ReadUInt32BigEndian(header[84..]), BinaryPrimitives.ReadUInt32BigEndian(header[88..]));
    }
}
