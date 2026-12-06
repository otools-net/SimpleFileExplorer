using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// Writes the HEVC pictures of a <see cref="HeifPicture"/> as one raw HEVC stream (Annex B: each NAL unit after a
/// start code), which ffmpeg decodes as a stream of frames (<c>-f hevc</c>). Each tile comes with its parameter sets,
/// so tiles configured differently decode too.
/// </summary>
internal static class HeifBitstream
{
    /// <summary>Writes the tiles of <paramref name="picture"/>, read from <paramref name="file"/>, in order.</summary>
    /// <exception cref="FormatException">A tile's data is not a sequence of NAL units.</exception>
    public static async Task WriteAsync(
        Stream file,
        HeifPicture picture,
        Stream output,
        CancellationToken cancellationToken
    )
    {
        foreach (var tile in picture.Tiles)
        {
            await output.WriteAsync(tile.Config.ParameterSets, cancellationToken);
            var data = await ReadAsync(file, tile.Location, cancellationToken);
            await output.WriteAsync(ToAnnexB(data, tile.Config.LengthSize), cancellationToken);
        }
    }

    private static async Task<byte[]> ReadAsync(Stream file, HeifLocation location, CancellationToken cancellationToken)
    {
        var data = new byte[location.Length];
        var at = 0;
        foreach (var (offset, length) in location.Extents)
        {
            if (offset + length > file.Length)
                throw new FormatException("A picture's data goes past the end of the file.");
            file.Position = offset;
            await file.ReadExactlyAsync(data.AsMemory(at, (int)length), cancellationToken);
            at += (int)length;
        }

        return data;
    }

    /// <summary>
    /// NAL units each after a length of <paramref name="lengthSize"/> bytes, given start codes instead.
    /// </summary>
    internal static byte[] ToAnnexB(ReadOnlySpan<byte> data, int lengthSize)
    {
        using var stream = new MemoryStream(data.Length + 64);
        var at = 0;
        while (at < data.Length)
        {
            if (data.Length - at < lengthSize)
                throw new FormatException("A NAL unit's length is cut short.");
            var length = lengthSize switch
            {
                1 => data[at],
                2 => BinaryPrimitives.ReadUInt16BigEndian(data[at..]),
                _ => BinaryPrimitives.ReadUInt32BigEndian(data[at..]),
            };
            at += lengthSize;
            if (length == 0 || (long)length > data.Length - at)
                throw new FormatException("A NAL unit goes past its picture's data.");
            stream.Write(HevcConfig.StartCode);
            stream.Write(data.Slice(at, (int)length));
            at += (int)length;
        }

        return stream.ToArray();
    }
}
