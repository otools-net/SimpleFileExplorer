using Otools.Net.Sfe.Core.Pictures.Iso;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>
/// The JPEG previews of a Canon CR3 file, an ISO base media file: the first sample of each track of <c>moov</c>
/// (<c>stsz</c> for its size, <c>stco</c> or <c>co64</c> for its place), one of which is the full-size JPEG; and the
/// orientation from <c>CMT1</c>, a TIFF block in one of moov's <c>uuid</c> boxes. MetadataExtractor 2.9.3 doesn't read
/// CR3 files.
/// </summary>
internal static class Cr3Previews
{
    /// <summary>A moov box larger than this is not read (a CR3's is a few hundred kilobytes).</summary>
    private const int MaxMoovBytes = 8 << 20;

    /// <summary>The places of the tracks' first samples, and the orientation; null when the file is not one.</summary>
    public static (List<(long Offset, long Length)> Places, int Orientation)? Find(Stream stream)
    {
        if (IsoBoxes.ReadTopLevel(stream, "moov", MaxMoovBytes) is not { } moov)
            return null;
        var places = new List<(long, long)>();
        var orientation = 1;
        foreach (var box in IsoBoxes.Children(moov))
        {
            var body = box.Body(moov);
            if (box.Type == "trak" && FirstSample(body) is { } sample)
                places.Add(sample);
            else if (box.Type == "uuid" && body.Length > 16 && Orientation(body[16..]) is { } found)
                orientation = found;
        }

        return (places, orientation);
    }

    /// <summary>Where the first sample of a track is: <c>mdia/minf/stbl</c>.</summary>
    private static (long, long)? FirstSample(ReadOnlySpan<byte> trak)
    {
        var boxes = Descend(Descend(Descend(trak, "mdia"), "minf"), "stbl");
        long? size = null;
        long? offset = null;
        foreach (var box in IsoBoxes.Children(boxes))
        {
            var cursor = new IsoCursor(box.Body(boxes));
            if (box.Type == "stsz")
                size = FirstSize(ref cursor);
            else if (box.Type is "stco" or "co64")
                offset = FirstOffset(ref cursor, box.Type == "co64");
        }

        return size is > 0 && offset is >= 0 ? (offset.Value, size.Value) : null;
    }

    private static long? FirstSize(ref IsoCursor cursor)
    {
        cursor.FullBox();
        var common = cursor.U32();
        if (cursor.U32() == 0)
            return null;
        return common != 0 ? common : cursor.U32();
    }

    private static long? FirstOffset(ref IsoCursor cursor, bool large)
    {
        cursor.FullBox();
        if (cursor.U32() == 0)
            return null;
        var offset = large ? cursor.U64() : cursor.U32();
        return offset <= long.MaxValue ? (long)offset : null;
    }

    /// <summary>The orientation of the TIFF block <c>CMT1</c> among the boxes of a uuid box.</summary>
    private static int? Orientation(ReadOnlySpan<byte> boxes)
    {
        foreach (var box in IsoBoxes.Children(boxes))
        {
            if (box.Type == "CMT1")
                return Indexing.MediaDimensions.ExifOrientation(box.Body(boxes)) is var value and > 0 ? value : null;
        }

        return null;
    }

    /// <summary>
    /// The body of the first box of type <paramref name="type"/> in <paramref name="parent"/>; empty if none.
    /// </summary>
    private static ReadOnlySpan<byte> Descend(ReadOnlySpan<byte> parent, string type)
    {
        foreach (var box in IsoBoxes.Children(parent))
        {
            if (box.Type == type)
                return box.Body(parent);
        }

        return default;
    }
}
