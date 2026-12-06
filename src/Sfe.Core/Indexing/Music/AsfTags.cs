using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// WMA files (ASF, Microsoft's published specification): in the header object, the Content Description object
/// (title, author) and the Extended Content Description object (<c>WM/AlbumTitle</c>, <c>WM/Year</c>…), texts in
/// UTF-16. Other objects, and values that aren't ours (<c>WM/Picture</c>), are passed by seeking.
/// </summary>
internal static class AsfTags
{
    /// <summary>Most objects or descriptors walked: a real file has a few dozen.</summary>
    private const int MaxEntries = 1000;

    private static readonly byte[] HeaderObject = GuidBytes("75B22630-668E-11CF-A6D9-00AA0062CE6C");
    private static readonly byte[] ContentDescription = GuidBytes("75B22633-668E-11CF-A6D9-00AA0062CE6C");
    private static readonly byte[] ExtendedContentDescription = GuidBytes("D2D0A440-E307-11D2-97F0-00A0C95EA850");

    private static readonly Dictionary<string, MusicField> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WM/AlbumTitle"] = MusicField.Album,
        ["WM/AlbumArtist"] = MusicField.AlbumArtist,
        ["WM/TrackNumber"] = MusicField.Track,
        ["WM/PartOfSet"] = MusicField.Disc,
        ["WM/Year"] = MusicField.Year,
        // ffmpeg writes the date under its own name.
        ["date"] = MusicField.Year,
        ["WM/Genre"] = MusicField.Genre,
    };

    /// <summary>Whether the bytes start an ASF file (its header object's GUID).</summary>
    public static bool IsStart(ReadOnlySpan<byte> start) => start.StartsWith(HeaderObject);

    /// <summary>Reads the description objects of the file's header.</summary>
    public static void Read(Stream stream, MusicTagsBuilder tags)
    {
        var header = TagBytes.ReadAt(stream, 0, 30);
        if (header.Length < 30)
            return;
        var end = (long)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(header.AsSpan(16)), (ulong)stream.Length);
        var position = 30L;
        for (var i = 0; i < MaxEntries && position + 24 <= end; i++)
        {
            var objectHeader = TagBytes.ReadAt(stream, position, 24);
            var size = BinaryPrimitives.ReadUInt64LittleEndian(objectHeader.AsSpan(16));
            if (size < 24 || size > (ulong)(end - position))
                return;
            var guid = objectHeader.AsSpan(0, 16);
            stream.Position = position + 24;
            if (guid.SequenceEqual(ContentDescription))
                ReadContentDescription(stream, tags);
            else if (guid.SequenceEqual(ExtendedContentDescription))
                ReadExtended(stream, position + (long)size, tags);
            position += (long)size;
        }
    }

    /// <summary>Five lengths, then the title, the author, the copyright, the description and the rating.</summary>
    private static void ReadContentDescription(Stream stream, MusicTagsBuilder tags)
    {
        var lengths = TagBytes.Read(stream, 10);
        var title = BinaryPrimitives.ReadUInt16LittleEndian(lengths);
        var author = BinaryPrimitives.ReadUInt16LittleEndian(lengths.AsSpan(2));
        tags.Set(MusicField.Title, TagBytes.Utf16(TagBytes.Read(stream, title)));
        tags.Set(MusicField.Artist, TagBytes.Utf16(TagBytes.Read(stream, author)));
    }

    /// <summary>A count, then descriptors: a name, a value type and a value.</summary>
    private static void ReadExtended(Stream stream, long end, MusicTagsBuilder tags)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(TagBytes.Read(stream, 2));
        for (var i = 0; i < Math.Min((int)count, MaxEntries) && stream.Position + 6 <= end; i++)
        {
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(TagBytes.Read(stream, 2));
            var name = TagBytes.Utf16(TagBytes.Read(stream, nameLength)).TrimEnd('\0');
            var typeAndLength = TagBytes.Read(stream, 4);
            var type = BinaryPrimitives.ReadUInt16LittleEndian(typeAndLength);
            var length = BinaryPrimitives.ReadUInt16LittleEndian(typeAndLength.AsSpan(2));
            if (stream.Position + length > end)
                return;
            if (Names.TryGetValue(name, out var field))
                SetValue(TagBytes.Read(stream, length), type, field, tags);
            else
                TagBytes.Skip(stream, length);
        }
    }

    /// <summary>A text (type 0), or a number: a double word (3), a quad word (4) or a word (5).</summary>
    private static void SetValue(byte[] value, ushort type, MusicField field, MusicTagsBuilder tags)
    {
        switch (type)
        {
            case 0:
                tags.Set(field, TagBytes.Utf16(value));
                break;
            case 3 when value.Length >= 4:
                tags.Set(field, BinaryPrimitives.ReadUInt32LittleEndian(value));
                break;
            case 4 when value.Length >= 8:
                tags.Set(field, (long)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(value), int.MaxValue));
                break;
            case 5 when value.Length >= 2:
                tags.Set(field, BinaryPrimitives.ReadUInt16LittleEndian(value));
                break;
        }
    }

    /// <summary>A GUID as ASF writes it: its first three fields little-endian, as .NET's own layout.</summary>
    private static byte[] GuidBytes(string guid) => new Guid(guid).ToByteArray();
}
