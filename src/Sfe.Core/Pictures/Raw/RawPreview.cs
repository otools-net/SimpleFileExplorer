using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Pictures.Raw;

/// <summary>The JPEG preview a camera stored in a RAW file: where it is, its size, and how to turn it.</summary>
/// <param name="Offset">Where the JPEG starts in the file.</param>
/// <param name="Length">Its bytes.</param>
/// <param name="Width">Its width, as stored.</param>
/// <param name="Height">Its height, as stored.</param>
/// <param name="Orientation">The RAW file's EXIF orientation (1 to 8; 1 or 0 upright).</param>
public sealed record RawPreview(long Offset, long Length, int Width, int Height, int Orientation)
{
    /// <summary>The ffmpeg filters showing it the right way up.</summary>
    public IReadOnlyList<string> Turns => PictureTurns.FromOrientation(Orientation);

    /// <summary>The size as shown: the sides swapped by a quarter turn.</summary>
    public PixelSize Shown => PictureTurns.SwapSides(Turns) ? new(Height, Width) : new(Width, Height);
}
