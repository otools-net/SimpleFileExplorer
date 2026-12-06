using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Iso;

/// <summary>
/// The boxes of an ISO base media file (ISO/IEC 14496-12): a 32-bit size and a type, a 64-bit size after them when the
/// size is 1, to the end of the parent when it is 0. Top-level boxes are found by seeking (a picture's data is never
/// read to find what follows it); the boxes inside one are read from its bytes.
/// </summary>
internal static class IsoBoxes
{
    /// <summary>Top-level boxes looked at before giving up: a picture has a handful.</summary>
    private const int MaxTopLevelBoxes = 64;

    /// <summary>The boxes inside <paramref name="body"/>, as offsets in it; a malformed size throws.</summary>
    public static List<IsoBox> Children(ReadOnlySpan<byte> body)
    {
        var boxes = new List<IsoBox>();
        var at = 0;
        while (body.Length - at >= 8)
        {
            var size = (long)BinaryPrimitives.ReadUInt32BigEndian(body[at..]);
            var type = System.Text.Encoding.Latin1.GetString(body.Slice(at + 4, 4));
            var header = 8;
            if (size == 1)
            {
                if (body.Length - at < 16)
                    throw new FormatException("A box's large size is cut short.");
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(body[(at + 8)..]);
                header = 16;
            }
            else if (size == 0)
            {
                size = body.Length - at;
            }

            if (size < header || size > body.Length - at)
                throw new FormatException($"The box '{type}' has a size of {size} bytes.");
            boxes.Add(new IsoBox(type, at + header, (int)size - header));
            at += (int)size;
        }

        return boxes;
    }

    /// <summary>
    /// The top-level box of type <paramref name="type"/> in <paramref name="stream"/> (positioned anywhere), its body
    /// read when it is at most <paramref name="maxBytes"/>; null when the file has none before its end, or it is
    /// larger. The first box must be <c>ftyp</c>, else the file is not an ISO file and null is returned.
    /// </summary>
    public static byte[]? ReadTopLevel(Stream stream, string type, int maxBytes)
    {
        var length = stream.Length;
        long at = 0;
        Span<byte> header = stackalloc byte[16];
        for (var index = 0; index < MaxTopLevelBoxes && length - at >= 8; index++)
        {
            stream.Position = at;
            stream.ReadExactly(header[..8]);
            var size = (long)BinaryPrimitives.ReadUInt32BigEndian(header);
            var boxType = System.Text.Encoding.Latin1.GetString(header.Slice(4, 4));
            if (index == 0 && boxType != "ftyp")
                return null;
            var headerSize = 8;
            if (size == 1)
            {
                stream.ReadExactly(header.Slice(8, 8));
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(header[8..]);
                headerSize = 16;
            }
            else if (size == 0)
            {
                size = length - at;
            }

            if (size < headerSize || size > length - at)
                return null;
            if (boxType == type)
                return size - headerSize <= maxBytes ? ReadBody(stream, (int)(size - headerSize)) : null;
            at += size;
        }

        return null;
    }

    private static byte[] ReadBody(Stream stream, int length)
    {
        var body = new byte[length];
        stream.ReadExactly(body);
        return body;
    }
}
