using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// APE tags (versions 1 and 2): at the end of Monkey's Audio, WavPack and Musepack files, and of some MP3 files before
/// their ID3v1 tag. A 32-byte footer ("APETAGEX") says where the items start; each is a key and a UTF-8 value.
/// Binary items (cover pictures) are passed by seeking.
/// </summary>
internal static class ApeTags
{
    private const int FooterLength = 32;

    /// <summary>Most items read: a real tag has a dozen.</summary>
    private const int MaxItems = 1000;

    private static readonly Dictionary<string, MusicField> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Title"] = MusicField.Title,
        ["Artist"] = MusicField.Artist,
        ["Album Artist"] = MusicField.AlbumArtist,
        ["AlbumArtist"] = MusicField.AlbumArtist,
        ["Album"] = MusicField.Album,
        ["Track"] = MusicField.Track,
        ["Disc"] = MusicField.Disc,
        ["Year"] = MusicField.Year,
        ["Genre"] = MusicField.Genre,
    };

    /// <summary>Reads the tag whose footer ends at <paramref name="end"/>, if there is one.</summary>
    public static void Read(Stream stream, long end, MusicTagsBuilder tags)
    {
        if (end < FooterLength)
            return;
        var footer = TagBytes.ReadAt(stream, end - FooterLength, FooterLength);
        if (footer.Length < FooterLength || TagBytes.Id(footer.AsSpan(0, 8)) != "APETAGEX")
            return;
        var size = BinaryPrimitives.ReadUInt32LittleEndian(footer.AsSpan(12));
        var count = BinaryPrimitives.ReadUInt32LittleEndian(footer.AsSpan(16));
        var itemsEnd = end - FooterLength;
        var itemsStart = end - size;
        if (size < FooterLength || itemsStart < 0)
            return;

        stream.Position = itemsStart;
        for (var i = 0; i < Math.Min(count, MaxItems) && stream.Position + 9 <= itemsEnd && !tags.IsComplete; i++)
        {
            if (!ReadItem(stream, itemsEnd, tags))
                return;
        }
    }

    /// <returns>false when the item goes past the tag's end: the rest can't be trusted.</returns>
    private static bool ReadItem(Stream stream, long itemsEnd, MusicTagsBuilder tags)
    {
        var header = TagBytes.Read(stream, 8);
        var valueSize = BinaryPrimitives.ReadUInt32LittleEndian(header);
        var isText = (BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)) & 0x6) == 0;
        var key = ReadKey(stream, itemsEnd);
        if (key is null || stream.Position + valueSize > itemsEnd)
            return false;
        if (isText && valueSize <= TagBytes.MaxValueBytes && Keys.TryGetValue(key, out var field))
            tags.Set(field, TagBytes.Utf8(TagBytes.Read(stream, (int)valueSize)));
        else
            TagBytes.Skip(stream, valueSize);
        return true;
    }

    /// <summary>The item's key: ASCII up to a NUL, 255 characters at most; null when there is no NUL.</summary>
    private static string? ReadKey(Stream stream, long itemsEnd)
    {
        var key = new List<byte>();
        while (stream.Position < itemsEnd && key.Count <= 255)
        {
            var b = stream.ReadByte();
            if (b <= 0)
                return b == 0 ? TagBytes.Id(key.ToArray()) : null;
            key.Add((byte)b);
        }
        return null;
    }
}
