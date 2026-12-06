using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// WAV files (RIFF): an ID3v2 tag in an <c>id3 </c> chunk, read first, then the <c>LIST</c> chunk of type
/// <c>INFO</c> (<c>INAM</c>, <c>IART</c>, <c>IPRD</c>…), whose texts say no encoding (UTF-8 when valid, else
/// ISO-8859-1). The audio data chunk is passed by seeking.
/// </summary>
internal static class RiffTags
{
    /// <summary>Most chunks walked: a real file has a handful.</summary>
    private const int MaxChunks = 1000;

    private static readonly Dictionary<string, MusicField> InfoItems = new(StringComparer.Ordinal)
    {
        ["INAM"] = MusicField.Title,
        ["IART"] = MusicField.Artist,
        ["IPRD"] = MusicField.Album,
        ["ITRK"] = MusicField.Track,
        ["IPRT"] = MusicField.Track,
        ["ICRD"] = MusicField.Year,
        ["IGNR"] = MusicField.Genre,
    };

    /// <summary>Whether the bytes start a WAV file ("RIFF", a size, "WAVE").</summary>
    public static bool IsStart(ReadOnlySpan<byte> start) =>
        start.Length >= 12 && start.StartsWith("RIFF"u8) && start[8..12].SequenceEqual("WAVE"u8);

    /// <summary>Reads the file's ID3 chunk, then its INFO list.</summary>
    public static void Read(Stream stream, MusicTagsBuilder tags)
    {
        (long Start, long End)? info = null;
        var position = 12L;
        for (var i = 0; i < MaxChunks && position + 8 <= stream.Length; i++)
        {
            var header = TagBytes.ReadAt(stream, position, 12);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
            var id = TagBytes.Id(header.AsSpan(0, 4));
            var content = position + 8;
            if (id is "id3 " or "ID3 ")
                Id3v2Tags.Read(stream, content, tags);
            else if (id == "LIST" && header.Length == 12 && TagBytes.Id(header.AsSpan(8, 4)) == "INFO")
                info = (content + 4, Math.Min(content + size, stream.Length));
            // Chunks are padded to an even length.
            position = content + size + (size & 1);
        }

        if (info is { } list)
            ReadInfo(stream, list.Start, list.End, tags);
    }

    private static void ReadInfo(Stream stream, long start, long end, MusicTagsBuilder tags)
    {
        var position = start;
        for (var i = 0; i < MaxChunks && position + 8 <= end; i++)
        {
            var header = TagBytes.ReadAt(stream, position, 8);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
            var content = position + 8;
            if (size > end - content)
                return;
            var isOurs = InfoItems.TryGetValue(TagBytes.Id(header.AsSpan(0, 4)), out var field);
            if (isOurs && size <= TagBytes.MaxValueBytes)
                tags.Set(field, TagBytes.Utf8OrLatin1(TagBytes.ReadAt(stream, content, (int)size)));
            position = content + size + (size & 1);
        }
    }
}
