using System.Text;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// Reading helpers shared by the tag formats: exact reads, skips by seeking (a cover picture is passed, never read),
/// and the text encodings tags use.
/// </summary>
internal static class TagBytes
{
    /// <summary>
    /// Longest value read for a text: a title or a name is far shorter; a longer one is a picture or a broken size, and
    /// is passed.
    /// </summary>
    public const int MaxValueBytes = 64 << 10;

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);

    /// <summary><paramref name="count"/> bytes from the stream's position; throws at its end.</summary>
    public static byte[] Read(Stream stream, int count)
    {
        var bytes = new byte[count];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// As many bytes as there are, up to <paramref name="count"/>, from <paramref name="position"/>: a tag at the end
    /// of a short file.
    /// </summary>
    public static byte[] ReadAt(Stream stream, long position, int count)
    {
        stream.Position = position;
        var bytes = new byte[count];
        var read = stream.ReadAtLeast(bytes, count, throwOnEndOfStream: false);
        return read == count ? bytes : bytes[..read];
    }

    /// <summary>Moves past <paramref name="count"/> bytes without reading them.</summary>
    public static void Skip(Stream stream, long count) => stream.Seek(count, SeekOrigin.Current);

    /// <summary>ISO-8859-1 (ID3v1, ID3v2's encoding 0).</summary>
    public static string Latin1(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);

    /// <summary>UTF-8 (Vorbis comments, APEv2, MP4).</summary>
    public static string Utf8(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes);

    /// <summary>UTF-16 little-endian (ASF).</summary>
    public static string Utf16(ReadOnlySpan<byte> bytes) => Encoding.Unicode.GetString(bytes);

    /// <summary>
    /// UTF-16 with its byte order mark (ID3v2's encoding 1), little-endian without one; big-endian when
    /// <paramref name="bigEndian"/> (ID3v2.4's encoding 2).
    /// </summary>
    public static string Utf16WithMark(ReadOnlySpan<byte> bytes, bool bigEndian)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes[2..]);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes[2..]);
        return bigEndian ? Encoding.BigEndianUnicode.GetString(bytes) : Encoding.Unicode.GetString(bytes);
    }

    /// <summary>
    /// A text whose encoding isn't said (RIFF INFO): UTF-8 when it is valid UTF-8, otherwise ISO-8859-1.
    /// </summary>
    public static string Utf8OrLatin1(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Latin1(bytes);
        }
    }

    /// <summary>The four bytes as ASCII (a chunk's, box's or frame's identifier).</summary>
    public static string Id(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);
}
