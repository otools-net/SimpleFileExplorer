using System.Buffers.Binary;

namespace Otools.Net.Sfe.Tests.Branding;

/// <summary>The first bytes of pictures, as the branding's check reads them (it never decodes the rest).</summary>
internal static class BrandingPictures
{
    /// <summary>A PNG's signature and header of <paramref name="width"/> × <paramref name="height"/>.</summary>
    public static byte[] Png(int width, int height, int length = 64)
    {
        var bytes = new byte[length];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 }.CopyTo(bytes, 0);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    /// <summary>An extended WebP header (<c>VP8X</c>), <paramref name="width"/> × <paramref name="height"/>.</summary>
    public static byte[] WebP(int width, int height)
    {
        var bytes = new byte[64];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
        "WEBPVP8X"u8.CopyTo(bytes.AsSpan(8));
        Write24(bytes.AsSpan(24), width - 1);
        Write24(bytes.AsSpan(27), height - 1);
        return bytes;

        static void Write24(Span<byte> at, int value)
        {
            at[0] = (byte)value;
            at[1] = (byte)(value >> 8);
            at[2] = (byte)(value >> 16);
        }
    }
}
