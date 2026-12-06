using Otools.Net.Sfe.Core.Pictures;

namespace Otools.Net.Sfe.Core.Indexing.PictureHashes;

/// <summary>
/// The perceptual hash of a picture: the 64-bit difference hash (<see cref="DifferenceHash"/>) of its thumbnail shrunk
/// to 9×8 grey pixels. Copies of a picture at another size, quality or format, or slightly cropped, differ by a few
/// bits (measured on the samples with 480-pixel thumbnails: 0 to 2 re-encoded, 4 resized to half, 4 with 3 % cut from
/// each side), other pictures by about 32 (agents/docs/features/similar-pictures.md).
/// </summary>
/// <remarks>
/// A difference hash rather than a DCT hash (pHash): it needs nothing but the 72 pixels ffmpeg's area scaling gives
/// (no transform, integers only), is what the video fingerprints already use, and recognises copies re-encoded, resized
/// and lightly cropped as well; pHash is steadier under contrast and gamma changes, which copies seldom have. Made from
/// the thumbnail SFE caches anyway, never from the original again: one decode of the original per picture, shared with
/// the listings.
/// </remarks>
public static class PictureHash
{
    /// <summary>
    /// The way hashes are made; raised when it changes, so that the "Hash pictures" task makes them again
    /// (<see cref="Data.FileEntry.PictureHashVersion"/>).
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// Pictures whose darkest and brightest of the 9×8 pixels are closer than this (a blank page, a black frame) hash
    /// alike whatever they show: they get no hash.
    /// </summary>
    public const int MinimumContrast = 16;

    /// <summary>Bits of a hash.</summary>
    public const int Bits = 64;

    /// <summary>The hash of a 9×8 grey picture, as stored; null when it is too flat to compare.</summary>
    public static long? FromGrey(ReadOnlySpan<byte> picture) =>
        DifferenceHash.ContrastOf(picture) < MinimumContrast ? null : unchecked((long)DifferenceHash.Of(picture));

    /// <summary>Bits that differ between two stored hashes (0 to 64).</summary>
    public static int Distance(long a, long b) => DifferenceHash.Distance(unchecked((ulong)a), unchecked((ulong)b));

    /// <summary>
    /// How alike two hashes <paramref name="distance"/> bits apart are, in percent (100 = the same hash).
    /// </summary>
    public static int Similarity(int distance) => (Bits - distance) * 100 / Bits;

    /// <summary>
    /// The most bits two hashes may differ by and still be <paramref name="minimumPercent"/> % alike.
    /// </summary>
    public static int MaxDistance(int minimumPercent) => Bits * (100 - minimumPercent) / 100;
}
