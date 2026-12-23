using System.Buffers.Binary;
using System.Globalization;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The preview an EPS file carries (Adobe Encapsulated PostScript File Format Specification 3.0, TN 5002): the TIFF
/// of a DOS EPS binary header; else, in the PostScript text, the image resources Photoshop writes as hex comments
/// (<c>%BeginPhotoshop:</c>, their thumbnail) or the XMP thumbnail Illustrator writes. The PostScript itself is never
/// run. A Windows metafile preview and the EPSI bitmap are not read: such a file has no thumbnail.
/// </summary>
internal static class EpsPreviews
{
    /// <summary>The DOS EPS binary header: C5 D0 D3 C6, then offsets and lengths, little-endian.</summary>
    private static readonly byte[] DosSignature = [0xC5, 0xD0, 0xD3, 0xC6];

    private const int DosHeaderBytes = 30;

    /// <summary>
    /// The largest TIFF preview read. ffmpeg is told its size (<c>-frame_size</c>): without a parser for TIFF, its
    /// pipe reader would cut it into 4 KB pieces and decode none.
    /// </summary>
    private const int MaxTiffBytes = 64 << 20;

    /// <summary>PostScript bytes looked through for the comments and the XMP.</summary>
    private const long MaxScannedBytes = 16 << 20;

    /// <summary>The largest Photoshop resources read from the comments (their thumbnail is a few kilobytes).</summary>
    private const int MaxPhotoshopBytes = 4 << 20;

    private static readonly byte[] PhotoshopMarker = "%BeginPhotoshop:"u8.ToArray();

    /// <summary>
    /// The preview of the EPS (or Illustrator) file in <paramref name="stream"/>, from its start; null when it has
    /// none SFE reads.
    /// </summary>
    /// <exception cref="EndOfStreamException">The file is cut short.</exception>
    public static PictureSource? Find(Stream stream)
    {
        var (start, length) = (0L, stream.Length);
        if (ReadDosHeader(stream) is { } header)
        {
            if (ReadTiff(stream, header) is { } tiff)
            {
                return PictureSource.Of(
                    tiff,
                    "tiff_pipe",
                    "-frame_size",
                    tiff.Length.ToString(CultureInfo.InvariantCulture)
                );
            }

            (start, length) = (header.PostScriptStart, header.PostScriptLength);
        }

        var end = Math.Min(start + Math.Min(length, MaxScannedBytes), stream.Length);
        stream.Position = start;
        if (StreamSearch.SkipPast(stream, PhotoshopMarker, end) && ReadPhotoshop(stream) is { } resources)
        {
            if (PhotoshopResources.Read(resources).Thumbnail is { } thumbnail)
                return PictureSource.Of(thumbnail, "jpeg_pipe");
        }

        stream.Position = start;
        return XmpThumbnails.Find(stream, end - start) is { } jpeg ? PictureSource.Of(jpeg, "jpeg_pipe") : null;
    }

    private sealed record DosHeader(long PostScriptStart, long PostScriptLength, long TiffStart, long TiffLength);

    private static DosHeader? ReadDosHeader(Stream stream)
    {
        stream.Position = 0;
        var header = new byte[DosHeaderBytes];
        if (stream.Length < DosHeaderBytes)
            return null;
        stream.ReadExactly(header);
        if (!header.AsSpan(0, 4).SequenceEqual(DosSignature))
            return null;
        long Read(int at) => BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(at));
        return new DosHeader(Read(4), Read(8), Read(20), Read(24));
    }

    /// <summary>The TIFF preview, when there is one within the file and it starts as a TIFF does.</summary>
    private static byte[]? ReadTiff(Stream stream, DosHeader header)
    {
        var fits =
            header.TiffLength is > 8 and <= MaxTiffBytes && header.TiffStart + header.TiffLength <= stream.Length;
        if (!fits)
            return null;
        stream.Position = header.TiffStart;
        var tiff = BigEndian.ReadBytes(stream, header.TiffLength, MaxTiffBytes);
        return tiff is [0x49, 0x49, 0x2A, 0, ..] or [0x4D, 0x4D, 0, 0x2A, ..] ? tiff : null;
    }

    /// <summary>
    /// The bytes of <c>%BeginPhotoshop: length</c> (the stream is just past the colon): hex digits on comment lines
    /// (<c>% 3842494D…</c>), <c>length</c> bytes of them; null when the length is missing or too large.
    /// </summary>
    private static byte[]? ReadPhotoshop(Stream stream)
    {
        var length = 0;
        int next;
        while ((next = stream.ReadByte()) == ' ') { }
        for (; next is >= '0' and <= '9' && length <= MaxPhotoshopBytes; next = stream.ReadByte())
            length = (length * 10) + (next - '0');
        if (length is 0 or > MaxPhotoshopBytes)
            return null;
        var bytes = new byte[length];
        var filled = 0;
        var high = -1;
        // Line breaks, spaces and the comments' '%' sit between the digits; anything more is a broken block.
        for (var read = 0L; filled < length && read < (3L * length) + 4096; read++)
        {
            if ((next = stream.ReadByte()) < 0)
                return null;
            if (HexValue(next) is not { } value)
                continue;
            if (high >= 0)
            {
                bytes[filled++] = (byte)((high << 4) | value);
                value = -1;
            }

            high = value;
        }

        return filled == length ? bytes : null;
    }

    private static int? HexValue(int c) =>
        c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'A' and <= 'F' => c - 'A' + 10,
            >= 'a' and <= 'f' => c - 'a' + 10,
            _ => null,
        };
}
