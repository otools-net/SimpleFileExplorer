namespace Otools.Net.Sfe.Core.Branding;

/// <summary>
/// The shades of an accent colour that each theme uses (agents/docs/features/branding.md): the colour itself when it
/// stands out from the theme's surface by <see cref="MinimumContrast"/> (WCAG 2's ratio for parts of the interface),
/// else the nearest lighter shade on the dark theme, darker on the light one. The web client's administration page
/// computes the same (<c>admin/branding/accent-shades.ts</c>): keep the two in step.
/// </summary>
/// <param name="Chosen">The colour as chosen (<c>#rrggbb</c>).</param>
/// <param name="Dark">The dark theme's shade.</param>
/// <param name="Light">The light theme's shade.</param>
public sealed record AccentShades(string Chosen, AccentShade Dark, AccentShade Light)
{
    /// <summary>The contrast an accent needs with the theme's surface.</summary>
    public const double MinimumContrast = 3;

    /// <summary>The dark theme's surface (<c>--surface</c> of <c>styles/base/colors.css</c>).</summary>
    public static readonly RgbColor DarkSurface = new(0x17, 0x1a, 0x21);

    /// <summary>The light theme's surface.</summary>
    public static readonly RgbColor LightSurface = RgbColor.White;

    /// <summary>The steps from the colour to white or black: each moves 2 % of the way further.</summary>
    private const int Steps = 50;

    /// <summary>The shades of <paramref name="accent"/>; null when it is not a colour (none chosen).</summary>
    public static AccentShades? Of(string? accent) =>
        RgbColor.Parse(accent) is { } color
            ? new AccentShades(
                color.ToString(),
                ShadeOn(color, DarkSurface, RgbColor.White),
                ShadeOn(color, LightSurface, RgbColor.Black)
            )
            : null;

    /// <summary>
    /// <paramref name="color"/>, or the first shade towards <paramref name="away"/> that stands out from
    /// <paramref name="surface"/>.
    /// </summary>
    private static AccentShade ShadeOn(RgbColor color, RgbColor surface, RgbColor away)
    {
        var shade = color;
        for (var step = 1; RgbColor.Contrast(shade, surface) < MinimumContrast && step <= Steps; step++)
            shade = color.Towards(away, step / (double)Steps);
        var text =
            RgbColor.Contrast(shade, RgbColor.Black) >= RgbColor.Contrast(shade, RgbColor.White)
                ? RgbColor.Black
                : RgbColor.White;
        return new AccentShade(
            shade.ToString(),
            text.ToString(),
            Math.Round(RgbColor.Contrast(shade, surface), 2),
            shade != color
        );
    }
}
