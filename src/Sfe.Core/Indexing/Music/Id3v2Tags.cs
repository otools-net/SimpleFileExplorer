using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// ID3v2 tags (versions 2.2, 2.3 and 2.4, from id3.org's specifications), at the start of MP3 and AAC files and in
/// WAV chunks: the text frames of <see cref="MusicTags"/>. Other frames (a cover picture of megabytes) are passed by
/// seeking, never read.
/// </summary>
internal static class Id3v2Tags
{
    /// <summary>Bytes of the tag's header (and of its footer, when it has one).</summary>
    public const int HeaderLength = 10;

    /// <summary>
    /// Most bytes read of a tag unsynchronised as a whole (2.2, 2.3), whose frames can't be passed by seeking.
    /// </summary>
    private const int MaxUnsynchronisedBytes = 1 << 20;

    private const byte Unsynchronised = 0x80;
    private const byte ExtendedHeader = 0x40;
    private const byte HasFooter = 0x10;

    private static readonly Dictionary<string, MusicField> Frames = new(StringComparer.Ordinal)
    {
        ["TIT2"] = MusicField.Title,
        ["TPE1"] = MusicField.Artist,
        ["TPE2"] = MusicField.AlbumArtist,
        ["TALB"] = MusicField.Album,
        ["TRCK"] = MusicField.Track,
        ["TPOS"] = MusicField.Disc,
        ["TDRC"] = MusicField.Year,
        ["TYER"] = MusicField.Year,
        ["TCON"] = MusicField.Genre,
        // Version 2.2's three-letter names.
        ["TT2"] = MusicField.Title,
        ["TP1"] = MusicField.Artist,
        ["TP2"] = MusicField.AlbumArtist,
        ["TAL"] = MusicField.Album,
        ["TRK"] = MusicField.Track,
        ["TPA"] = MusicField.Disc,
        ["TYE"] = MusicField.Year,
        ["TCO"] = MusicField.Genre,
    };

    /// <summary>A tag's frames: in the file itself, or in a copy with its unsynchronisation removed.</summary>
    private sealed record FrameArea(Stream Stream, long End, int Version);

    /// <summary>Whether the bytes start an ID3v2 tag ("ID3", a version, flags, a size of 7-bit bytes).</summary>
    public static bool IsHeader(ReadOnlySpan<byte> header) =>
        header.Length >= HeaderLength
        && header[0] == 'I'
        && header[1] == 'D'
        && header[2] == '3'
        && header[3] < 0xFF
        && header[4] < 0xFF
        && (header[6] | header[7] | header[8] | header[9]) < 0x80;

    /// <summary>
    /// Reads the tag at <paramref name="start"/> into <paramref name="tags"/>.
    /// </summary>
    /// <returns>The tag's length, header and footer included; 0 when there is none there.</returns>
    public static long Read(Stream stream, long start, MusicTagsBuilder tags)
    {
        var header = TagBytes.ReadAt(stream, start, HeaderLength);
        if (!IsHeader(header))
            return 0;
        var size = SyncSafe(header.AsSpan(6));
        var flags = header[5];
        var length = HeaderLength + size + ((flags & HasFooter) != 0 ? HeaderLength : 0);
        int version = header[3];
        // 2.2's flag 0x40 is compression, whose scheme was never defined.
        if (version is < 2 or > 4 || version == 2 && (flags & ExtendedHeader) != 0)
            return length;

        var area = FrameAreaOf(stream, start + HeaderLength, size, version, flags);
        ReadFrames(area, tags);
        return length;
    }

    /// <summary>Where the frames are, past an extended header.</summary>
    private static FrameArea FrameAreaOf(Stream stream, long start, long size, int version, byte flags)
    {
        stream.Position = start;
        var end = start + size;
        if ((flags & Unsynchronised) != 0 && version < 4)
        {
            // Unsynchronisation of the whole tag (2.2, 2.3) changes the frames' sizes: read it, then remove it.
            var bytes = RemoveUnsynchronisation(TagBytes.Read(stream, (int)Math.Min(size, MaxUnsynchronisedBytes)));
            stream = new MemoryStream(bytes, writable: false);
            end = bytes.Length;
        }

        if ((flags & ExtendedHeader) != 0)
        {
            var extended = TagBytes.Read(stream, 4);
            // 2.3 counts the bytes after its size; 2.4 counts the whole extended header, as a 7-bit number.
            TagBytes.Skip(
                stream,
                version == 3 ? BinaryPrimitives.ReadUInt32BigEndian(extended) : SyncSafe(extended) - 4
            );
        }
        return new FrameArea(stream, end, version);
    }

    private static void ReadFrames(FrameArea area, MusicTagsBuilder tags)
    {
        var (stream, end, version) = area;
        var headerLength = version == 2 ? 6 : 10;
        while (stream.Position + headerLength <= end && !tags.IsComplete)
        {
            var header = TagBytes.Read(stream, headerLength);
            if (header[0] == 0)
                return; // Padding.
            var id = TagBytes.Id(header.AsSpan(0, version == 2 ? 3 : 4));
            var size = FrameSize(header, version);
            if (size <= 0 || stream.Position + size > end)
                return;
            if (!Frames.TryGetValue(id, out var field) || size > TagBytes.MaxValueBytes)
            {
                TagBytes.Skip(stream, size);
                continue;
            }

            var data = Content(TagBytes.Read(stream, (int)size), header, version);
            if (data is { Length: > 0 })
                tags.Set(field, field == MusicField.Genre ? Id3Genres.FromId3v2(Text(data)) : Text(data));
        }
    }

    private static long FrameSize(byte[] header, int version) =>
        version switch
        {
            2 => (header[3] << 16) | (header[4] << 8) | header[5],
            3 => BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(4)),
            _ => SyncSafe(header.AsSpan(4)),
        };

    /// <summary>
    /// The frame's data without what its flags add before it (group, data length); null when it is compressed or
    /// encrypted, which text frames never are in practice.
    /// </summary>
    private static byte[]? Content(byte[] data, byte[] header, int version)
    {
        if (version == 2)
            return data;
        var flags = header[9];
        if (version == 3)
        {
            if ((flags & 0xC0) != 0)
                return null;
            return (flags & 0x20) != 0 ? data[1..] : data;
        }

        if ((flags & 0x0C) != 0)
            return null;
        var skip = ((flags & 0x40) != 0 ? 1 : 0) + ((flags & 0x01) != 0 ? 4 : 0);
        if (skip > data.Length)
            return null;
        var content = data[skip..];
        return (flags & 0x02) != 0 ? RemoveUnsynchronisation(content) : content;
    }

    /// <summary>A text frame's value: its first byte says the encoding.</summary>
    private static string Text(byte[] data)
    {
        var text = data.AsSpan(1);
        return data[0] switch
        {
            1 => TagBytes.Utf16WithMark(text, bigEndian: false),
            2 => TagBytes.Utf16WithMark(text, bigEndian: true),
            3 => TagBytes.Utf8(text),
            _ => TagBytes.Latin1(text),
        };
    }

    /// <summary>Four bytes of 7 bits each, most significant first.</summary>
    private static int SyncSafe(ReadOnlySpan<byte> bytes) =>
        ((bytes[0] & 0x7F) << 21) | ((bytes[1] & 0x7F) << 14) | ((bytes[2] & 0x7F) << 7) | (bytes[3] & 0x7F);

    /// <summary>The bytes with each 0x00 written after a 0xFF taken out again.</summary>
    private static byte[] RemoveUnsynchronisation(byte[] bytes)
    {
        var kept = new List<byte>(bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            kept.Add(bytes[i]);
            if (bytes[i] == 0xFF && i + 1 < bytes.Length && bytes[i + 1] == 0x00)
                i++;
        }
        return [.. kept];
    }
}
