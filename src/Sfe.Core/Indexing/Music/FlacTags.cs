namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// FLAC files (Xiph's format specification): "fLaC", then metadata blocks, each after a 4-byte header (last-block
/// bit, type, length). The VORBIS_COMMENT block (type 4) holds the tags; the others (a PICTURE of megabytes) are passed
/// by seeking.
/// </summary>
internal static class FlacTags
{
    /// <summary>Most bytes of a comment block read: comments that come after are left out.</summary>
    internal const int MaxCommentBytes = 1 << 20;

    private const int VorbisComment = 4;

    /// <summary>Most blocks walked before the audio: a real file has a handful.</summary>
    private const int MaxBlocks = 1000;

    /// <summary>Whether the bytes start a FLAC stream.</summary>
    public static bool IsStart(ReadOnlySpan<byte> start) => start.StartsWith("fLaC"u8);

    /// <summary>Reads the comments of the stream that starts at <paramref name="start"/> ("fLaC").</summary>
    public static void Read(Stream stream, long start, MusicTagsBuilder tags)
    {
        stream.Position = start + 4;
        for (var i = 0; i < MaxBlocks; i++)
        {
            var header = TagBytes.ReadAt(stream, stream.Position, 4);
            if (header.Length < 4)
                return;
            var length = (header[1] << 16) | (header[2] << 8) | header[3];
            if ((header[0] & 0x7F) == VorbisComment)
            {
                VorbisComments.Read(TagBytes.Read(stream, Math.Min(length, MaxCommentBytes)), tags);
                return;
            }
            if ((header[0] & 0x80) != 0)
                return;
            TagBytes.Skip(stream, length);
        }
    }
}
