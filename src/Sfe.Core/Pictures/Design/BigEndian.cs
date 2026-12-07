using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// Big-endian numbers read from a stream (Photoshop documents are big-endian); a file cut short throws
/// <see cref="EndOfStreamException"/>.
/// </summary>
internal static class BigEndian
{
    public static ushort ReadUInt16(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[2];
        stream.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt16BigEndian(bytes);
    }

    public static uint ReadUInt32(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }

    public static ulong ReadUInt64(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt64BigEndian(bytes);
    }

    /// <summary>
    /// <paramref name="count"/> bytes read; <paramref name="max"/> is checked first, so a length taken from the file
    /// never sizes a buffer beyond it.
    /// </summary>
    /// <exception cref="FormatException">More than <paramref name="max"/> bytes are asked for.</exception>
    public static byte[] ReadBytes(Stream stream, long count, int max)
    {
        if (count < 0 || count > max)
            throw new FormatException($"A part of {count:N0} bytes is larger than the {max:N0} allowed.");
        var bytes = new byte[count];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Moves <paramref name="count"/> bytes forward, within the stream's length.</summary>
    /// <exception cref="EndOfStreamException">That is past the end of the file.</exception>
    public static void Skip(Stream stream, long count)
    {
        if (count < 0 || stream.Length - stream.Position < count)
            throw new EndOfStreamException("A part of the file reaches past its end.");
        stream.Seek(count, SeekOrigin.Current);
    }
}
