using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// Vorbis comments (Xiph's specification), the tags of FLAC, Ogg Vorbis and Opus files: a vendor string, then
/// "KEY=value" texts in UTF-8, each after its little-endian length. Keys ignore case.
/// </summary>
internal static class VorbisComments
{
    private static readonly Dictionary<string, MusicField> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TITLE"] = MusicField.Title,
        ["ARTIST"] = MusicField.Artist,
        ["ALBUMARTIST"] = MusicField.AlbumArtist,
        ["ALBUM ARTIST"] = MusicField.AlbumArtist,
        ["ALBUM_ARTIST"] = MusicField.AlbumArtist,
        ["ALBUM"] = MusicField.Album,
        ["TRACKNUMBER"] = MusicField.Track,
        ["DISCNUMBER"] = MusicField.Disc,
        ["DATE"] = MusicField.Year,
        ["YEAR"] = MusicField.Year,
        ["GENRE"] = MusicField.Genre,
    };

    /// <summary>
    /// Reads the comments in <paramref name="block"/>; a block cut short (a packet capped before a cover picture it
    /// holds) gives the comments before the cut.
    /// </summary>
    public static void Read(ReadOnlySpan<byte> block, MusicTagsBuilder tags)
    {
        if (!TrySkipLength(ref block) || block.Length < 4)
            return;
        var count = BinaryPrimitives.ReadUInt32LittleEndian(block);
        block = block[4..];
        for (var i = 0u; i < count && block.Length >= 4 && !tags.IsComplete; i++)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(block);
            if (length > block.Length - 4)
                return;
            Add(block.Slice(4, (int)length), tags);
            block = block[(4 + (int)length)..];
        }
    }

    /// <summary>Moves past the vendor string; false when the block is shorter than it says.</summary>
    private static bool TrySkipLength(ref ReadOnlySpan<byte> block)
    {
        if (block.Length < 4)
            return false;
        var length = BinaryPrimitives.ReadUInt32LittleEndian(block);
        if (length > block.Length - 4)
            return false;
        block = block[(4 + (int)length)..];
        return true;
    }

    private static void Add(ReadOnlySpan<byte> comment, MusicTagsBuilder tags)
    {
        var equals = comment.IndexOf((byte)'=');
        // A picture (METADATA_BLOCK_PICTURE) or a lyric is no field of ours: never decoded.
        if (equals <= 0 || comment.Length - equals > TagBytes.MaxValueBytes)
            return;
        if (Keys.TryGetValue(TagBytes.Id(comment[..equals]), out var field))
            tags.Set(field, TagBytes.Utf8(comment[(equals + 1)..]));
    }
}
