namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// The ID3v1 tag (and its 1.1 track number): the last 128 bytes of an MP3 file, "TAG" then fixed fields in
/// ISO-8859-1. Read last, for what the other tags leave unknown.
/// </summary>
internal static class Id3v1Tags
{
    /// <summary>Bytes of the tag.</summary>
    public const int Length = 128;

    /// <summary>The tag at the end of the file; null when it has none.</summary>
    public static byte[]? Find(Stream stream)
    {
        if (stream.Length < Length)
            return null;
        var tag = TagBytes.ReadAt(stream, stream.Length - Length, Length);
        return tag.Length == Length && tag.AsSpan().StartsWith("TAG"u8) ? tag : null;
    }

    /// <summary>Gives the tag's fields to <paramref name="tags"/>.</summary>
    public static void Add(byte[] tag, MusicTagsBuilder tags)
    {
        tags.Set(MusicField.Title, Field(tag, 3, 30));
        tags.Set(MusicField.Artist, Field(tag, 33, 30));
        tags.Set(MusicField.Album, Field(tag, 63, 30));
        tags.Set(MusicField.Year, Field(tag, 93, 4));
        // 1.1: a zero before the comment's last byte makes that byte the track number.
        if (tag[125] == 0 && tag[126] != 0)
            tags.Set(MusicField.Track, tag[126]);
        tags.Set(MusicField.Genre, Id3Genres.Name(tag[127]));
    }

    /// <summary>A field, its padding (NULs or spaces) left out by the builder.</summary>
    private static string Field(byte[] tag, int start, int length) => TagBytes.Latin1(tag.AsSpan(start, length));
}
