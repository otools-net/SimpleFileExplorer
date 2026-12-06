using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// The frame header (SOF) of a JPEG: its coding and size, read by walking the segments before it (ITU T.81 B.1).
/// RAW files hold JPEGs of two sorts: previews (baseline or progressive: <see cref="IsPicture"/>) and lossless ones
/// holding the sensor's data (SOF3), which no browser shows.
/// </summary>
/// <param name="Marker">The SOF marker's second byte: 0xC0 baseline, 0xC1 extended, 0xC2 progressive, 0xC3
/// lossless…</param>
/// <param name="Width">Samples per line.</param>
/// <param name="Height">Lines.</param>
internal readonly record struct JpegFrame(byte Marker, int Width, int Height)
{
    /// <summary>Bytes of a JPEG's start read to find its frame header (its tables come first).</summary>
    internal const int HeadBytes = 64 << 10;

    /// <summary>
    /// A picture a browser shows: baseline, extended or progressive Huffman coding, both sides known.
    /// </summary>
    public bool IsPicture => Marker is 0xC0 or 0xC1 or 0xC2 && Width > 0 && Height > 0;

    /// <summary>
    /// The frame header of the JPEG starting <paramref name="head"/>; null when it's not a JPEG or not found.
    /// </summary>
    public static JpegFrame? Read(ReadOnlySpan<byte> head)
    {
        if (head.Length < 4 || head[0] != 0xFF || head[1] != 0xD8)
            return null;
        var at = 2;
        while (head.Length - at >= 4)
        {
            if (head[at] != 0xFF)
                return null;
            var marker = head[at + 1];
            if (marker == 0xFF)
            {
                at++;
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(head[(at + 2)..]);
            if (IsFrameHeader(marker))
                return head.Length - at >= 9 ? Frame(marker, head[(at + 4)..]) : null;
            if (marker is 0xD9 or 0xDA || length < 2)
                return null;
            at += 2 + length;
        }

        return null;
    }

    private static JpegFrame Frame(byte marker, ReadOnlySpan<byte> header) =>
        new(
            marker,
            BinaryPrimitives.ReadUInt16BigEndian(header[3..]),
            BinaryPrimitives.ReadUInt16BigEndian(header[1..])
        );

    /// <summary>SOF0 to SOF15, without DHT (C4), JPG (C8) and DAC (CC), which share the range.</summary>
    private static bool IsFrameHeader(byte marker) => marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);
}
