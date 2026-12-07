using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Branding;

/// <summary>
/// What a picture sent for the branding must be (agents/docs/features/branding.md): anyone's bytes until checked, so
/// only PNG, JPEG or WebP by their first bytes (never by the name or the type the browser sent), within a size and a
/// number of pixels that no browser struggles with. SVG is refused: it can hold scripts and links.
/// </summary>
public static class BrandingImageCheck
{
    /// <summary>The largest logo, in bytes.</summary>
    public const int MaxLogoBytes = 1024 * 1024;

    /// <summary>The largest background, in bytes.</summary>
    public const int MaxBackgroundBytes = 10 * 1024 * 1024;

    /// <summary>The most pixels of a logo (2048 × 2048).</summary>
    public const long MaxLogoPixels = 2048L * 2048;

    /// <summary>The most pixels of a background (a little more than 8K, 7680 × 4320).</summary>
    public const long MaxBackgroundPixels = 40_000_000;

    /// <summary>The longest side of any picture.</summary>
    public const int MaxSide = 16384;

    /// <summary>The largest picture of <paramref name="kind"/>, in bytes.</summary>
    public static int MaxBytes(BrandingImageKind kind) =>
        kind == BrandingImageKind.Logo ? MaxLogoBytes : MaxBackgroundBytes;

    /// <summary>
    /// The format of <paramref name="content"/>, or why it is refused: not a picture accepted, too large, its size
    /// unreadable.
    /// </summary>
    public static (BrandingImageFormat? Format, string? Problem) Check(BrandingImageKind kind, byte[] content)
    {
        if (content.Length == 0)
            return (null, "The file is empty.");
        if (content.Length > MaxBytes(kind))
            return (null, $"The picture is too large: {MaxBytes(kind) / (1024 * 1024)} MB at most.");
        if (FormatOf(content) is not { } format)
        {
            return (
                null,
                LooksLikeMarkup(content)
                    ? "SVG pictures aren't accepted, as they can hold scripts: use a PNG, JPEG or WebP picture."
                    : "Only PNG, JPEG and WebP pictures are accepted."
            );
        }

        using var stream = new MemoryStream(content, writable: false);
        if (MediaDimensions.ReadImageHeader(stream) is not { IsKnown: true } size)
            return (null, "The picture's size can't be read: the file may be damaged.");
        var maxPixels = kind == BrandingImageKind.Logo ? MaxLogoPixels : MaxBackgroundPixels;
        if (size.Width > MaxSide || size.Height > MaxSide || (long)size.Width * size.Height > maxPixels)
        {
            return (
                null,
                $"The picture is too large: {size.Width} × {size.Height} pixels, {maxPixels / 1_000_000.0:0.#} "
                    + "million pixels at most."
            );
        }

        return (format, null);
    }

    /// <summary>The format of the first bytes of <paramref name="content"/>; null for any other.</summary>
    internal static BrandingImageFormat? FormatOf(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 16 && content[..8].SequenceEqual<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return content[12..16].SequenceEqual("IHDR"u8) ? BrandingImageFormat.Png : null;
        if (content.Length >= 4 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
            return BrandingImageFormat.Jpeg;
        if (content.Length >= 16 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8))
            return BrandingImageFormat.WebP;
        return null;
    }

    /// <summary>Text starting with <c>&lt;</c> (after spaces and a byte order mark): SVG, HTML, XML.</summary>
    private static bool LooksLikeMarkup(ReadOnlySpan<byte> content)
    {
        var start = content.StartsWith<byte>([0xEF, 0xBB, 0xBF]) ? content[3..] : content;
        var first = start.IndexOfAnyExcept(" \t\r\n"u8);
        return first >= 0 && start[first] == (byte)'<';
    }
}
