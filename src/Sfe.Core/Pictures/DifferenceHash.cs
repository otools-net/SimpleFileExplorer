using System.Numerics;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// The 64-bit difference hash (dHash) of a picture shrunk to 9×8 grey pixels: each bit says whether a pixel is
/// brighter than its right neighbour, row by row. Copies of a picture at another size, quality or format shrink to
/// nearly the same pixels, so their hashes differ by a few bits where other pictures differ by about half of them.
/// Used for each frame of a video's fingerprint (<see cref="Trickplay.VideoFingerprint"/>).
/// </summary>
public static class DifferenceHash
{
    /// <summary>Size of the grey picture hashed.</summary>
    public const int PixelWidth = 9,
        PixelHeight = 8,
        PictureBytes = PixelWidth * PixelHeight;

    /// <summary>The hash of one 9×8 grey picture (<see cref="PictureBytes"/> bytes, row by row).</summary>
    public static ulong Of(ReadOnlySpan<byte> picture)
    {
        ulong hash = 0;
        for (var y = 0; y < PixelHeight; y++)
        {
            for (var x = 0; x < PixelWidth - 1; x++)
            {
                hash <<= 1;
                if (picture[y * PixelWidth + x] > picture[y * PixelWidth + x + 1])
                    hash |= 1;
            }
        }

        return hash;
    }

    /// <summary>
    /// Difference between the brightest and the darkest pixel: a flat picture (black, a fade, a blank page) hashes
    /// alike whatever it shows, so it is left out of comparisons under some contrast.
    /// </summary>
    public static byte ContrastOf(ReadOnlySpan<byte> picture)
    {
        byte min = 255,
            max = 0;
        foreach (var value in picture[..PictureBytes])
        {
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        return (byte)(max - min);
    }

    /// <summary>Bits that differ between two hashes (0 to 64).</summary>
    public static int Distance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);
}
