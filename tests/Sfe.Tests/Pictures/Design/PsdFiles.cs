using System.Buffers.Binary;

namespace Otools.Net.Sfe.Tests.Pictures.Design;

/// <summary>
/// Small Photoshop documents written by the tests (the specification's sections, nothing else): raw rows, one
/// value per channel everywhere, so a test reads what colour the composite should be.
/// </summary>
internal static class PsdFiles
{
    public const int Grayscale = 1;
    public const int Indexed = 2;
    public const int Rgb = 3;
    public const int Cmyk = 4;
    public const int Lab = 9;

    /// <summary>
    /// A document whose channels are each filled with one value (<paramref name="values"/>, one per channel), raw
    /// (compression 0) unless <paramref name="compression"/> says otherwise.
    /// </summary>
    public static byte[] Filled(
        int mode,
        int width,
        int height,
        byte[] values,
        byte[]? colorModeData = null,
        byte[]? resources = null,
        ushort compression = 0
    )
    {
        var stream = new MemoryStream();
        stream.Write("8BPS"u8);
        Write16(stream, 1);
        stream.Write(new byte[6]);
        Write16(stream, values.Length);
        Write32(stream, height);
        Write32(stream, width);
        Write16(stream, 8);
        Write16(stream, mode);
        Write32(stream, colorModeData?.Length ?? 0);
        stream.Write(colorModeData ?? []);
        Write32(stream, resources?.Length ?? 0);
        stream.Write(resources ?? []);
        Write32(stream, 0);
        Write16(stream, compression);
        foreach (var value in values)
            stream.Write(Enumerable.Repeat(value, width * height).ToArray());
        return stream.ToArray();
    }

    /// <summary>A thumbnail resource (1036) holding <paramref name="jpeg"/>.</summary>
    public static byte[] ThumbnailResource(byte[] jpeg)
    {
        var data = new MemoryStream();
        Write32(data, 1);
        Write32(data, 160);
        Write32(data, 120);
        Write32(data, 480);
        Write32(data, 480 * 120);
        Write32(data, jpeg.Length);
        Write16(data, 24);
        Write16(data, 1);
        data.Write(jpeg);
        return Resource(1036, data.ToArray());
    }

    /// <summary>A resource block: 8BIM, id, empty name, size, data padded to even.</summary>
    public static byte[] Resource(int id, byte[] data)
    {
        var stream = new MemoryStream();
        stream.Write("8BIM"u8);
        Write16(stream, id);
        stream.Write(new byte[2]);
        Write32(stream, data.Length);
        stream.Write(data);
        if (data.Length % 2 == 1)
            stream.WriteByte(0);
        return stream.ToArray();
    }

    private static void Write16(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)value);
        stream.Write(bytes);
    }

    private static void Write32(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)value);
        stream.Write(bytes);
    }
}
