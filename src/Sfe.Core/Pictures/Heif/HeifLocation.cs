using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// Where an item's bytes are (an entry of <c>iloc</c>): in the file, or in the meta box's <c>idat</c>.
/// </summary>
/// <param name="InMeta">Construction method 1: the offsets are in <c>idat</c>; else (method 0) in the file.</param>
/// <param name="Extents">The pieces, in order: absolute offsets (the base offset added) and lengths.</param>
internal sealed record HeifLocation(bool InMeta, IReadOnlyList<(long Offset, long Length)> Extents)
{
    /// <summary>Pieces of one item at most.</summary>
    private const int MaxExtents = 1024;

    /// <summary>The bytes the item takes in all.</summary>
    public long Length => Extents.Sum(extent => extent.Length);

    /// <summary>
    /// <c>iloc</c> (versions 0 to 2): each item's location. Items made by method 2 (from other items) are left out:
    /// no picture SFE shows is.
    /// </summary>
    public static void ReadAll(ReadOnlySpan<byte> body, Dictionary<uint, HeifLocation> locations)
    {
        var cursor = new IsoCursor(body);
        var (version, _) = cursor.FullBox();
        var sizes = cursor.U8();
        var (offsetSize, lengthSize) = (sizes >> 4, sizes & 0xF);
        var more = cursor.U8();
        var baseOffsetSize = more >> 4;
        var indexSize = version > 0 ? more & 0xF : 0;
        var count = version < 2 ? cursor.U16() : cursor.U32();
        if (count > HeifMeta.MaxItems)
            throw new FormatException("Too many item locations.");
        for (var i = 0; i < count; i++)
        {
            var id = version < 2 ? cursor.U16() : cursor.U32();
            var method = version > 0 ? cursor.U16() & 0xF : 0;
            cursor.U16();
            var baseOffset = cursor.Sized(baseOffsetSize);
            var extentCount = cursor.U16();
            if (extentCount is 0 or > MaxExtents)
                throw new FormatException("An item in no or too many pieces.");
            var extents = new (long, long)[extentCount];
            for (var e = 0; e < extentCount; e++)
            {
                cursor.Sized(indexSize);
                var offset = cursor.Sized(offsetSize);
                var length = cursor.Sized(lengthSize);
                extents[e] = (Checked(baseOffset + offset), Checked(length));
            }

            if (method is 0 or 1)
                locations[id] = new HeifLocation(method == 1, extents);
        }
    }

    private static long Checked(ulong value) =>
        value <= long.MaxValue / 2 ? (long)value : throw new FormatException("An offset beyond any file.");
}
