using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// The HEVC decoder configuration of a HEIF picture (<c>hvcC</c>, ISO/IEC 14496-15 8.3.3): its parameter sets (VPS,
/// SPS, PPS…) as an Annex B stream ffmpeg's raw HEVC reader takes, and how long the length before each NAL unit of the
/// picture's data is.
/// </summary>
/// <param name="ParameterSets">Every NAL unit of the record, each after a start code (00 00 00 01).</param>
/// <param name="LengthSize">1, 2 or 4: the bytes of the length before each NAL unit of the item's data.</param>
internal sealed record HevcConfig(byte[] ParameterSets, int LengthSize)
{
    /// <summary>The start code put before each NAL unit of an Annex B stream.</summary>
    public static ReadOnlySpan<byte> StartCode => [0, 0, 0, 1];

    /// <summary>The configuration in an <c>hvcC</c> box's body.</summary>
    /// <exception cref="FormatException">The record is malformed.</exception>
    public static HevcConfig Parse(ReadOnlySpan<byte> body)
    {
        var cursor = new IsoCursor(body);
        // Version, profile, tier and level, chroma and bit depths, frame rate: 21 bytes, then the length size.
        cursor.Skip(21);
        var lengthSize = (cursor.U8() & 3) + 1;
        if (lengthSize == 3)
            throw new FormatException("NAL unit lengths of 3 bytes.");
        var arrays = cursor.U8();
        using var stream = new MemoryStream();
        for (var a = 0; a < arrays; a++)
        {
            cursor.U8();
            var units = cursor.U16();
            for (var u = 0; u < units; u++)
            {
                var length = cursor.U16();
                stream.Write(StartCode);
                stream.Write(cursor.Take(length));
            }
        }

        return stream.Length > 0
            ? new HevcConfig(stream.ToArray(), lengthSize)
            : throw new FormatException("No parameter sets.");
    }
}
