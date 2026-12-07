namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The header of a Photoshop document (Adobe Photoshop File Formats Specification, "File Header Section"): 26 bytes,
/// big-endian.
/// </summary>
/// <param name="IsLarge">A large document (PSB, version 2): some lengths take 8 bytes, row counts 4.</param>
/// <param name="Channels">Channels of the composite picture, alpha and spot channels included (1–56).</param>
/// <param name="Height">Rows (1–30 000, PSB 300 000).</param>
/// <param name="Width">Columns (1–30 000, PSB 300 000).</param>
/// <param name="Depth">Bits per channel: 1, 8, 16 or 32.</param>
/// <param name="Mode">Color mode: 0 bitmap, 1 grayscale, 2 indexed, 3 RGB, 4 CMYK, 7 multichannel, 8 duotone, 9
/// Lab.</param>
internal sealed record PsdHeader(bool IsLarge, int Channels, int Height, int Width, int Depth, int Mode)
{
    public const int Grayscale = 1;
    public const int Indexed = 2;
    public const int Rgb = 3;
    public const int Cmyk = 4;
    public const int Duotone = 8;

    /// <summary>
    /// The header at the start of <paramref name="stream"/>; null when it isn't a Photoshop document's.
    /// </summary>
    /// <exception cref="EndOfStreamException">The file is shorter than a header.</exception>
    public static PsdHeader? Read(Stream stream)
    {
        Span<byte> signature = stackalloc byte[4];
        stream.ReadExactly(signature);
        if (!signature.SequenceEqual("8BPS"u8))
            return null;
        var version = BigEndian.ReadUInt16(stream);
        BigEndian.Skip(stream, 6);
        var channels = BigEndian.ReadUInt16(stream);
        var height = BigEndian.ReadUInt32(stream);
        var width = BigEndian.ReadUInt32(stream);
        var depth = BigEndian.ReadUInt16(stream);
        var mode = BigEndian.ReadUInt16(stream);
        var largest = version == 2 ? 300_000u : 30_000u;
        var valid =
            version is 1 or 2
            && channels is >= 1 and <= 56
            && height is >= 1
            && height <= largest
            && width is >= 1
            && width <= largest
            && depth is 1 or 8 or 16 or 32;
        return valid ? new PsdHeader(version == 2, channels, (int)height, (int)width, depth, mode) : null;
    }

    /// <summary>
    /// The composite's color channels SFE draws: 1 (gray, indexed), 3 (RGB), 4 (CMYK); 0 for other modes.
    /// </summary>
    public int ColorChannels =>
        Mode switch
        {
            Grayscale or Duotone or Indexed => 1,
            Rgb => 3,
            Cmyk => 4,
            _ => 0,
        };

    /// <summary>
    /// SFE can draw the composite picture: 8 or 16 bits per channel in a mode it knows (32-bit, bitmap, Lab and
    /// multichannel documents use their thumbnail), with all its color channels present.
    /// </summary>
    public bool IsDrawable => Depth is 8 or 16 && ColorChannels > 0 && Channels >= ColorChannels;

    /// <summary>Bytes of one row of one channel, uncompressed.</summary>
    public int RowBytes => Width * (Depth / 8);
}
