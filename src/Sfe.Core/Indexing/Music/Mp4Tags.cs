using System.Buffers.Binary;
using System.Text;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// MP4 and M4A files (ISO/IEC 14496-12 boxes, with iTunes' item list): <c>moov/udta/meta/ilst</c> (or
/// <c>moov/meta/ilst</c>) holds one box per tag (<c>©nam</c>, <c>©ART</c>, <c>trkn</c>…), its value in a
/// <c>data</c> box. Boxes are walked by their sizes: the media data and a cover picture are passed by seeking.
/// </summary>
internal static class Mp4Tags
{
    /// <summary>Most boxes walked in all: a real file has a few dozen on the way to its tags.</summary>
    private const int MaxBoxes = 10_000;

    private static readonly Dictionary<string, MusicField> Items = new(StringComparer.Ordinal)
    {
        ["©nam"] = MusicField.Title,
        ["©ART"] = MusicField.Artist,
        ["aART"] = MusicField.AlbumArtist,
        ["©alb"] = MusicField.Album,
        ["trkn"] = MusicField.Track,
        ["disk"] = MusicField.Disc,
        ["©day"] = MusicField.Year,
        ["©gen"] = MusicField.Genre,
        ["gnre"] = MusicField.Genre,
    };

    /// <summary>A box: its type, where its content starts and where it ends.</summary>
    private readonly record struct Box(string Type, long Content, long End);

    /// <summary>Whether the bytes start an MP4 file: its first box is <c>ftyp</c>.</summary>
    public static bool IsStart(ReadOnlySpan<byte> start) => start.Length >= 8 && start[4..8].SequenceEqual("ftyp"u8);

    /// <summary>Reads the item list of the file's movie box.</summary>
    public static void Read(Stream stream, MusicTagsBuilder tags)
    {
        var walked = 0;
        var moov = Find(stream, 0, stream.Length, "moov", ref walked);
        if (moov is not { } movie)
            return;
        var meta = Find(stream, movie.Content, movie.End, "udta", ref walked) is { } user
            ? Find(stream, user.Content, user.End, "meta", ref walked)
            : null;
        meta ??= Find(stream, movie.Content, movie.End, "meta", ref walked);
        if (meta is not { } found)
            return;
        var list = Find(stream, MetaChildren(stream, found), found.End, "ilst", ref walked);
        if (list is { } items)
            ReadItems(stream, items, tags, ref walked);
    }

    /// <summary>
    /// Where a <c>meta</c> box's children start: after a version and flags in iTunes' files (a full box), at once in
    /// QuickTime's.
    /// </summary>
    private static long MetaChildren(Stream stream, Box meta)
    {
        var start = TagBytes.ReadAt(stream, meta.Content, 4);
        return start.Length == 4 && BinaryPrimitives.ReadUInt32BigEndian(start) == 0 ? meta.Content + 4 : meta.Content;
    }

    private static void ReadItems(Stream stream, Box list, MusicTagsBuilder tags, ref int walked)
    {
        var position = list.Content;
        while (ReadBox(stream, position, list.End, ref walked) is { } item && !tags.IsComplete)
        {
            position = item.End;
            if (!Items.TryGetValue(item.Type, out var field))
                continue;
            if (Find(stream, item.Content, item.End, "data", ref walked) is { } data)
                ReadValue(stream, data, field, item.Type, tags);
        }
    }

    /// <summary>A <c>data</c> box's value: a type (4 bytes), a locale (4 bytes), then the value.</summary>
    private static void ReadValue(Stream stream, Box data, MusicField field, string item, MusicTagsBuilder tags)
    {
        var length = data.End - data.Content;
        if (length < 8 || length > TagBytes.MaxValueBytes)
            return;
        var bytes = TagBytes.ReadAt(stream, data.Content, (int)length);
        var type = BinaryPrimitives.ReadUInt32BigEndian(bytes) & 0xFFFFFF;
        var value = bytes.AsSpan(8);
        switch (item)
        {
            // Track and disc: two reserved bytes, the number, then the total.
            case "trkn" or "disk" when value.Length >= 4:
                tags.Set(field, BinaryPrimitives.ReadUInt16BigEndian(value[2..]));
                break;
            // ID3's genre number plus one.
            case "gnre" when value.Length >= 2:
                tags.Set(field, Id3Genres.Name(BinaryPrimitives.ReadUInt16BigEndian(value) - 1));
                break;
            case "trkn" or "disk" or "gnre":
                break;
            default:
                tags.Set(field, type == 2 ? Encoding.BigEndianUnicode.GetString(value) : TagBytes.Utf8(value));
                break;
        }
    }

    /// <summary>The first box of <paramref name="type"/> among those from <paramref name="start"/>.</summary>
    private static Box? Find(Stream stream, long start, long end, string type, ref int walked)
    {
        var position = start;
        while (ReadBox(stream, position, end, ref walked) is { } box)
        {
            if (box.Type == type)
                return box;
            position = box.End;
        }
        return null;
    }

    /// <summary>The box at <paramref name="position"/>; null at the end, past it, or after too many boxes.</summary>
    private static Box? ReadBox(Stream stream, long position, long end, ref int walked)
    {
        if (position + 8 > end || ++walked > MaxBoxes)
            return null;
        var header = TagBytes.ReadAt(stream, position, 16);
        if (header.Length < 8)
            return null;
        long size = BinaryPrimitives.ReadUInt32BigEndian(header);
        var type = TagBytes.Id(header.AsSpan(4, 4));
        var content = position + 8;
        if (size == 1 && header.Length == 16)
        {
            size = (long)Math.Min(BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8)), long.MaxValue);
            content += 8;
        }
        else if (size == 0)
        {
            size = end - position;
        }

        return size < content - position || size > end - position ? null : new Box(type, content, position + size);
    }
}
