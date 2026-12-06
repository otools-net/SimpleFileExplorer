namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// Ogg files (RFC 3533) of Vorbis, Opus or FLAC: the second packet of the first stream holds the Vorbis comments,
/// after a 3 and "vorbis", "OpusTags" or a FLAC block header. Pages are read up to the end of that packet, capped at
/// <see cref="FlacTags.MaxCommentBytes"/> (a cover picture in the comments is cut, the texts before it kept).
/// </summary>
internal static class OggTags
{
    private const int PageHeaderLength = 27;

    private static readonly byte[] VorbisIdentification = [1, .. "vorbis"u8];
    private static readonly byte[] VorbisCommentHeader = [3, .. "vorbis"u8];
    private static readonly byte[] FlacIdentification = [0x7F, .. "FLAC"u8];

    /// <summary>Most pages walked: the comment packet starts on the second page and is cut at its cap.</summary>
    private const int MaxPages = 1000;

    /// <summary>A packet being put together from the segments of one or more pages.</summary>
    private sealed class Packets
    {
        public int Count { get; set; }
        public MemoryStream Current { get; } = new();
        public byte[]? First { get; set; }
    }

    /// <summary>Whether the bytes start an Ogg page.</summary>
    public static bool IsStart(ReadOnlySpan<byte> start) => start.StartsWith("OggS"u8);

    /// <summary>Reads the comments of the file's first stream.</summary>
    public static void Read(Stream stream, MusicTagsBuilder tags)
    {
        stream.Position = 0;
        var packets = new Packets();
        uint? serial = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var header = TagBytes.ReadAt(stream, stream.Position, PageHeaderLength);
            if (header.Length < PageHeaderLength || !IsStart(header))
                return;
            var segments = TagBytes.Read(stream, header[26]);
            var body = TagBytes.Read(stream, segments.Sum(s => s));
            var pageSerial = BitConverter.ToUInt32(header, 14);
            serial ??= pageSerial;
            // Another stream's pages (a video's, in a multiplexed file) are passed.
            if (pageSerial == serial && AddPage(segments, body, packets) is { } comments)
            {
                ReadComments(packets.First!, comments, tags);
                return;
            }
        }
    }

    /// <summary>Adds the page's segments to the packets; the second packet once it is complete (or capped).</summary>
    private static byte[]? AddPage(byte[] segments, byte[] body, Packets packets)
    {
        var offset = 0;
        foreach (var length in segments)
        {
            packets.Current.Write(body, offset, length);
            offset += length;
            var capped = packets.Count == 1 && packets.Current.Length >= FlacTags.MaxCommentBytes;
            if (length == 255 && !capped)
                continue;
            var packet = packets.Current.ToArray();
            packets.Current.SetLength(0);
            if (packets.Count++ == 1)
                return packet;
            packets.First = packet;
        }
        return null;
    }

    /// <summary>The comments of a Vorbis, Opus or FLAC stream, as its first packet says it is.</summary>
    private static void ReadComments(byte[] first, byte[] comments, MusicTagsBuilder tags)
    {
        var span = comments.AsSpan();
        if (first.AsSpan().StartsWith(VorbisIdentification) && span.StartsWith(VorbisCommentHeader))
            VorbisComments.Read(span[7..], tags);
        else if (first.AsSpan().StartsWith("OpusHead"u8) && span.StartsWith("OpusTags"u8))
            VorbisComments.Read(span[8..], tags);
        else if (first.AsSpan().StartsWith(FlacIdentification) && span.Length > 4 && (span[0] & 0x7F) == 4)
            VorbisComments.Read(span[4..], tags);
    }
}
