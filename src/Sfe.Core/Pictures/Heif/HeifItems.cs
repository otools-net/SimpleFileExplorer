using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// The item boxes of a HEIF meta box: its handler, the primary item, the items' types and references.
/// </summary>
internal static class HeifItems
{
    /// <summary>
    /// A picture's meta box has the handler <c>pict</c>; anything else (a video's metadata) is not one.
    /// </summary>
    public static void CheckHandler(ReadOnlySpan<byte> body)
    {
        var cursor = new IsoCursor(body);
        cursor.FullBox();
        cursor.U32();
        if (cursor.FourCc() != "pict")
            throw new FormatException("The meta box doesn't describe a picture.");
    }

    /// <summary><c>pitm</c>: the primary item's id.</summary>
    public static uint ReadPrimary(ReadOnlySpan<byte> body)
    {
        var cursor = new IsoCursor(body);
        var (version, _) = cursor.FullBox();
        return cursor.Id(version);
    }

    /// <summary>
    /// <c>iinf</c>: each item's type, from its <c>infe</c> boxes of version 2 or 3 (older ones have none).
    /// </summary>
    public static void ReadInfos(ReadOnlySpan<byte> body, Dictionary<uint, string> types)
    {
        var cursor = new IsoCursor(body);
        var (version, _) = cursor.FullBox();
        cursor.Id(version);
        var entries = body[cursor.Position..];
        foreach (var box in IsoBoxes.Children(entries))
        {
            if (box.Type != "infe")
                continue;
            if (types.Count >= HeifMeta.MaxItems)
                throw new FormatException("Too many items.");
            var entry = new IsoCursor(box.Body(entries));
            var (infeVersion, _) = entry.FullBox();
            if (infeVersion < 2)
                continue;
            var id = infeVersion == 2 ? entry.U16() : entry.U32();
            entry.U16();
            types[id] = entry.FourCc();
        }
    }

    /// <summary>
    /// <c>iref</c>: the references of type <paramref name="type"/>, from each item to the ones it names.
    /// </summary>
    public static void ReadReferences(ReadOnlySpan<byte> body, string type, Dictionary<uint, uint[]> references)
    {
        var cursor = new IsoCursor(body);
        var (version, _) = cursor.FullBox();
        var inner = body[cursor.Position..];
        foreach (var box in IsoBoxes.Children(inner))
        {
            if (box.Type != type)
                continue;
            var reference = new IsoCursor(box.Body(inner));
            var from = reference.Id(version);
            var count = reference.U16();
            if (count > HeifMeta.MaxItems)
                throw new FormatException("Too many references.");
            var to = new uint[count];
            for (var i = 0; i < count; i++)
                to[i] = reference.Id(version);
            references[from] = to;
        }
    }
}
