using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// An item property of a HEIF file (a box of <c>ipco</c>): <c>hvcC</c> (the HEVC decoder configuration), <c>ispe</c>
/// (the size), <c>irot</c> (rotation), <c>imir</c> (mirror)… kept as its body, read when used.
/// </summary>
/// <param name="Type">The box type.</param>
/// <param name="Body">The box's body.</param>
internal sealed record HeifProperty(string Type, byte[] Body)
{
    /// <summary>Properties of one file at most.</summary>
    private const int MaxProperties = 4096;

    /// <summary>
    /// <c>iprp</c>: the properties of <c>ipco</c>, and which apply to each item (<c>ipma</c>, as indexes in
    /// <paramref name="properties"/>; ipma counts from 1, 0 meaning none).
    /// </summary>
    public static void ReadAll(
        ReadOnlySpan<byte> body,
        List<HeifProperty> properties,
        Dictionary<uint, List<int>> associations
    )
    {
        foreach (var box in IsoBoxes.Children(body))
        {
            var inner = box.Body(body);
            if (box.Type == "ipco")
                ReadProperties(inner, properties);
            else if (box.Type == "ipma")
                ReadAssociations(inner, associations);
        }
    }

    private static void ReadProperties(ReadOnlySpan<byte> body, List<HeifProperty> properties)
    {
        foreach (var property in IsoBoxes.Children(body))
        {
            if (properties.Count >= MaxProperties)
                throw new FormatException("Too many properties.");
            properties.Add(new HeifProperty(property.Type, property.Body(body).ToArray()));
        }
    }

    private static void ReadAssociations(ReadOnlySpan<byte> body, Dictionary<uint, List<int>> associations)
    {
        var cursor = new IsoCursor(body);
        var (version, flags) = cursor.FullBox();
        var count = cursor.U32();
        if (count > HeifMeta.MaxItems)
            throw new FormatException("Too many items with properties.");
        for (var i = 0; i < count; i++)
        {
            var item = version < 1 ? cursor.U16() : cursor.U32();
            var indexes = associations.TryGetValue(item, out var known) ? known : associations[item] = [];
            int properties = cursor.U8();
            for (var p = 0; p < properties; p++)
            {
                // The top bit says "essential"; the rest is the index, from 1.
                var index = (flags & 1) != 0 ? cursor.U16() & 0x7FFF : cursor.U8() & 0x7F;
                indexes.Add(index - 1);
            }
        }
    }

    /// <summary><c>ispe</c>: the picture's width and height, as coded.</summary>
    public (int Width, int Height) Size()
    {
        var cursor = new IsoCursor(Body);
        cursor.FullBox();
        var width = cursor.U32();
        var height = cursor.U32();
        return width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue
            ? ((int)width, (int)height)
            : throw new FormatException("A picture without size.");
    }
}
