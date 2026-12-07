using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// Where each row of the composite picture's color channels is in a Photoshop document ("Image Data Section"): one
/// plane per channel, rows stored raw or PackBits-compressed, the compressed rows' byte counts in a table before them
/// (2 bytes each, 4 in a PSB). Only the first channels, the color ones, are located: alpha and spot channels follow.
/// </summary>
internal sealed class PsdRows
{
    private const ushort Raw = 0;
    private const ushort PackBits = 1;

    private readonly long _start;
    private readonly int _height;
    private readonly int _rowBytes;

    /// <summary>
    /// For compressed rows: where each row starts, channel after channel, and one more past the last.
    /// </summary>
    private readonly long[]? _starts;

    private PsdRows(long start, int height, int rowBytes, long[]? starts)
    {
        _start = start;
        _height = height;
        _rowBytes = rowBytes;
        _starts = starts;
    }

    /// <summary>The rows are PackBits-compressed.</summary>
    public bool IsCompressed => _starts is not null;

    /// <summary>The rows of the image data at <paramref name="stream"/>'s position.</summary>
    /// <returns>Null when its compression is one SFE doesn't read (ZIP, only seen in layers).</returns>
    /// <exception cref="FormatException">The byte counts don't fit the file.</exception>
    /// <exception cref="EndOfStreamException">The file is cut short.</exception>
    public static PsdRows? Read(Stream stream, PsdHeader header)
    {
        var compression = BigEndian.ReadUInt16(stream);
        var channels = header.ColorChannels;
        if (compression == Raw)
        {
            var size = (long)channels * header.Height * header.RowBytes;
            if (stream.Length - stream.Position < size)
                throw new FormatException("The composite picture is cut short.");
            return new PsdRows(stream.Position, header.Height, header.RowBytes, null);
        }

        return compression == PackBits ? ReadCompressed(stream, header) : null;
    }

    private static PsdRows ReadCompressed(Stream stream, PsdHeader header)
    {
        var countSize = header.IsLarge ? 4 : 2;
        var rows = header.ColorChannels * header.Height;
        var counts = new byte[rows * countSize];
        stream.ReadExactly(counts);
        // The table holds a count for every row of every channel; the data starts after all of them.
        var dataStart = stream.Position - counts.Length + (long)header.Channels * header.Height * countSize;
        var starts = new long[rows + 1];
        starts[0] = dataStart;
        // PackBits grows a row by one byte in 128 at worst: anything longer is not a row.
        var longest = header.RowBytes + (header.RowBytes / 128) + 2;
        for (var row = 0; row < rows; row++)
        {
            var count = header.IsLarge
                ? BinaryPrimitives.ReadUInt32BigEndian(counts.AsSpan(row * 4))
                : BinaryPrimitives.ReadUInt16BigEndian(counts.AsSpan(row * 2));
            if (count > longest)
                throw new FormatException($"A compressed row of {count:N0} bytes is longer than possible.");
            starts[row + 1] = starts[row] + count;
        }

        if (starts[rows] > stream.Length)
            throw new FormatException("The composite picture is cut short.");
        return new PsdRows(dataStart, header.Height, header.RowBytes, starts);
    }

    /// <summary>Where row <paramref name="y"/> of color channel <paramref name="channel"/> is, and its bytes.</summary>
    public (long Offset, int Length) Row(int channel, int y)
    {
        var index = (channel * _height) + y;
        return _starts is null
            ? (_start + ((long)index * _rowBytes), _rowBytes)
            : (_starts[index], (int)(_starts[index + 1] - _starts[index]));
    }
}
