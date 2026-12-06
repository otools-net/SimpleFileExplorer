using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// What the <c>meta</c> box of a HEIF file says about its items (ISO/IEC 23008-12): the primary picture, each item's
/// type, where its bytes are, the pictures a grid is made of, and the properties (decoder configuration, size,
/// rotation, mirror) attached to each item.
/// </summary>
internal sealed class HeifMeta
{
    /// <summary>Items read from one file at most: a phone's photo has a few dozen (the tiles of its grid).</summary>
    internal const int MaxItems = 4096;

    /// <summary>The primary item's id (<c>pitm</c>).</summary>
    public uint Primary { get; set; }

    /// <summary>Each item's type (<c>iinf</c>): <c>hvc1</c>, <c>grid</c>, <c>Exif</c>…</summary>
    public Dictionary<uint, string> Types { get; } = [];

    /// <summary>Where each item's bytes are (<c>iloc</c>).</summary>
    public Dictionary<uint, HeifLocation> Locations { get; } = [];

    /// <summary>The items a derived picture (a grid) is made of, in order (<c>iref</c>, type <c>dimg</c>).</summary>
    public Dictionary<uint, uint[]> Sources { get; } = [];

    /// <summary>The properties (<c>ipco</c>), each item pointing to some of them.</summary>
    public List<HeifProperty> Properties { get; } = [];

    /// <summary>
    /// The properties of each item, in the order they apply (<c>ipma</c>): indexes in <see cref="Properties"/>.
    /// </summary>
    public Dictionary<uint, List<int>> Associations { get; } = [];

    /// <summary>
    /// The bytes of items stored in the meta box itself (<c>idat</c>; a grid's description often is).
    /// </summary>
    public byte[] Data { get; set; } = [];

    /// <summary>The properties of an item, in order.</summary>
    public IEnumerable<HeifProperty> PropertiesOf(uint item) =>
        Associations.TryGetValue(item, out var indexes)
            ? indexes.Where(index => index >= 0 && index < Properties.Count).Select(index => Properties[index])
            : [];

    /// <summary>
    /// The meta box of a picture (<paramref name="body"/>: after its size and type); throws when malformed.
    /// </summary>
    /// <exception cref="FormatException">The box is malformed or describes no picture.</exception>
    public static HeifMeta Parse(ReadOnlySpan<byte> body)
    {
        var cursor = new IsoCursor(body);
        cursor.FullBox();
        var inner = body[cursor.Position..];
        var meta = new HeifMeta();
        foreach (var box in IsoBoxes.Children(inner))
            meta.Read(box.Type, box.Body(inner));
        if (meta.Primary == 0 || !meta.Types.ContainsKey(meta.Primary))
            throw new FormatException("No primary picture.");
        return meta;
    }

    private void Read(string type, ReadOnlySpan<byte> body)
    {
        switch (type)
        {
            case "hdlr":
                HeifItems.CheckHandler(body);
                break;
            case "pitm":
                Primary = HeifItems.ReadPrimary(body);
                break;
            case "iinf":
                HeifItems.ReadInfos(body, Types);
                break;
            case "iref":
                HeifItems.ReadReferences(body, "dimg", Sources);
                break;
            case "iloc":
                HeifLocation.ReadAll(body, Locations);
                break;
            case "iprp":
                HeifProperty.ReadAll(body, Properties, Associations);
                break;
            case "idat":
                Data = body.ToArray();
                break;
        }
    }
}
