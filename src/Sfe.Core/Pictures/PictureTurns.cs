namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// The turns and mirrors that show a stored picture the right way up, as ffmpeg filters applied in order: from an EXIF
/// orientation (1 to 8), or from HEIF's <c>irot</c> and <c>imir</c> properties.
/// </summary>
public static class PictureTurns
{
    /// <summary>
    /// EXIF orientation (TIFF 6.0 tag 0x0112) as filters: 2 mirrored left to right, 3 upside down, 4 mirrored top to
    /// bottom, 5 transposed, 6 turned a quarter clockwise, 7 transversed, 8 a quarter anticlockwise; none for 1 and
    /// anything unknown.
    /// </summary>
    public static IReadOnlyList<string> FromOrientation(int orientation) =>
        orientation switch
        {
            2 => ["hflip"],
            3 => ["hflip", "vflip"],
            4 => ["vflip"],
            5 => ["transpose=cclock_flip"],
            6 => ["transpose=clock"],
            7 => ["transpose=clock_flip"],
            8 => ["transpose=cclock"],
            _ => [],
        };

    /// <summary>HEIF <c>irot</c>: anticlockwise quarter turns (0 to 3).</summary>
    public static IReadOnlyList<string> FromAnticlockwiseQuarters(int quarters) =>
        (quarters & 3) switch
        {
            1 => ["transpose=cclock"],
            2 => ["hflip", "vflip"],
            3 => ["transpose=clock"],
            _ => [],
        };

    /// <summary>
    /// HEIF <c>imir</c>: 0 mirrors about the vertical axis (left and right swap), 1 about the horizontal one.
    /// </summary>
    public static string FromMirrorAxis(int axis) => (axis & 1) == 0 ? "hflip" : "vflip";

    /// <summary>The filters swap the width and the height (an odd number of quarter turns).</summary>
    public static bool SwapSides(IEnumerable<string> filters) =>
        filters.Count(filter => filter.StartsWith("transpose", StringComparison.Ordinal)) % 2 == 1;
}
