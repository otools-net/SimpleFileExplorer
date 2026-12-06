namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// Finds the primary picture of a HEIF file (HEIC) from its <c>meta</c> box alone (ISO/IEC 23008-12): the picture's
/// data is never read here. Built from the specification, without libheif (LGPL): ffmpeg decodes the HEVC pictures
/// (<see cref="HeifBitstream"/>), which works with every ffmpeg version SFE supports, also those that can't read
/// HEIF files themselves (before 7.0) or their grids (before 7.1).
/// </summary>
internal static class HeifReader
{
    /// <summary>A meta box larger than this is not read: a phone's photo has one of a few kilobytes.</summary>
    internal const int MaxMetaBytes = 4 << 20;

    /// <summary>The pictures' data read for one picture at most (a 200-megapixel photo is ~40 MB).</summary>
    internal const long MaxCodedBytes = 256L << 20;

    /// <summary>Tiles of a grid at most (a 48-megapixel phone photo has 48).</summary>
    internal const int MaxTiles = 1024;

    /// <summary>
    /// The primary picture of the HEIF file in <paramref name="stream"/>; null when the file is not one SFE can show
    /// (not a HEIF file, a picture coded otherwise than HEVC, an item made of other items in another way).
    /// </summary>
    /// <exception cref="FormatException">The file is malformed.</exception>
    /// <exception cref="IOException">The file is cut short or can't be read.</exception>
    public static HeifPicture? Read(Stream stream)
    {
        if (Iso.IsoBoxes.ReadTopLevel(stream, "meta", MaxMetaBytes) is not { } body)
            return null;
        var meta = HeifMeta.Parse(body);
        var primary = meta.Primary;
        var turns = Turns(meta, primary);
        return meta.Types[primary] switch
        {
            "hvc1" => Plain(meta, primary, turns),
            "grid" => Grid(meta, primary, stream, turns),
            _ => null,
        };
    }

    private static HeifPicture? Plain(HeifMeta meta, uint item, IReadOnlyList<string> turns)
    {
        if (Tile(meta, item) is not { } tile || Size(meta, item) is not { } size)
            return null;
        return new HeifPicture(size.Width, size.Height, [tile], 0, turns);
    }

    /// <summary>
    /// A grid (ISO/IEC 23008-12 6.6.2.3): its description (rows, columns, output size) is the item's data, its
    /// tiles the items it references (<c>dimg</c>), row by row.
    /// </summary>
    private static HeifPicture? Grid(HeifMeta meta, uint item, Stream stream, IReadOnlyList<string> turns)
    {
        if (!meta.Locations.TryGetValue(item, out var location) || !meta.Sources.TryGetValue(item, out var sources))
            return null;
        var description = ReadSmall(location, meta.Data, stream);
        if (description.Length < 8)
            throw new FormatException("A grid without its description.");
        var rows = description[2] + 1;
        var columns = description[3] + 1;
        var large = (description[1] & 1) != 0;
        var width = large ? ReadUInt32(description, 4) : description[4] << 8 | description[5];
        var height = large ? ReadUInt32(description, 8) : description[6] << 8 | description[7];
        if (sources.Length != rows * columns || sources.Length > MaxTiles || width <= 0 || height <= 0)
            throw new FormatException("A grid whose tiles don't fill it.");
        var tiles = new List<HeifTile>(sources.Length);
        foreach (var source in sources)
        {
            if (Tile(meta, source) is not { } tile)
                return null;
            tiles.Add(tile);
        }

        var picture = new HeifPicture(width, height, tiles, columns, turns);
        return picture.CodedLength <= MaxCodedBytes ? picture : null;
    }

    private static int ReadUInt32(byte[] bytes, int at) =>
        bytes.Length >= at + 4
        && System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(at)) is var value and <= int.MaxValue
            ? (int)value
            : throw new FormatException("A grid's size is cut short or too large.");

    /// <summary>An HEVC picture item with its configuration, its data in the file.</summary>
    private static HeifTile? Tile(HeifMeta meta, uint item)
    {
        if (!meta.Types.TryGetValue(item, out var type) || type != "hvc1")
            return null;
        if (!meta.Locations.TryGetValue(item, out var location) || location.InMeta || location.Length == 0)
            return null;
        var config = meta.PropertiesOf(item).FirstOrDefault(property => property.Type == "hvcC");
        if (config is null || location.Length > MaxCodedBytes)
            return null;
        return new HeifTile(HevcConfig.Parse(config.Body), location);
    }

    private static (int Width, int Height)? Size(HeifMeta meta, uint item) =>
        meta.PropertiesOf(item).FirstOrDefault(property => property.Type == "ispe")?.Size();

    /// <summary>The <c>irot</c> and <c>imir</c> properties of the item, in the order they apply.</summary>
    private static List<string> Turns(HeifMeta meta, uint item)
    {
        var turns = new List<string>();
        foreach (var property in meta.PropertiesOf(item))
        {
            if (property.Type == "irot" && property.Body.Length >= 1)
                turns.AddRange(PictureTurns.FromAnticlockwiseQuarters(property.Body[0]));
            else if (property.Type == "imir" && property.Body.Length >= 1)
                turns.Add(PictureTurns.FromMirrorAxis(property.Body[0]));
        }

        return turns;
    }

    /// <summary>The bytes of a small item (a grid's description: 8 or 12 bytes), from idat or the file.</summary>
    private static byte[] ReadSmall(HeifLocation location, byte[] idat, Stream stream)
    {
        if (location.Length is <= 0 or > 64)
            throw new FormatException("A grid description of an unexpected size.");
        using var bytes = new MemoryStream();
        foreach (var (offset, length) in location.Extents)
        {
            if (location.InMeta)
            {
                if (offset + length > idat.Length)
                    throw new FormatException("An item beyond idat.");
                bytes.Write(idat, (int)offset, (int)length);
                continue;
            }

            var chunk = new byte[length];
            stream.Position = offset;
            stream.ReadExactly(chunk);
            bytes.Write(chunk);
        }

        return bytes.ToArray();
    }
}
