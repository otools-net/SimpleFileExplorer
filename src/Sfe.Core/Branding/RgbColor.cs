using System.Globalization;

namespace Otools.Net.Sfe.Core.Branding;

/// <summary>A colour of the sRGB space, as CSS writes it (<c>#rrggbb</c>).</summary>
public readonly record struct RgbColor(byte R, byte G, byte B)
{
    /// <summary>White, the light theme's surface.</summary>
    public static readonly RgbColor White = new(255, 255, 255);

    /// <summary>Black.</summary>
    public static readonly RgbColor Black = new(0, 0, 0);

    /// <summary><c>#rrggbb</c> or <c>#rgb</c>, any case; null for anything else.</summary>
    public static RgbColor? Parse(string? text)
    {
        var hex = text?.Trim();
        if (hex is not { Length: 4 or 7 } || hex[0] != '#' || hex.AsSpan(1).ContainsAnyExcept(HexDigits))
            return null;
        if (hex.Length == 4)
            hex = $"#{hex[1]}{hex[1]}{hex[2]}{hex[2]}{hex[3]}{hex[3]}";
        return new RgbColor(Byte(hex, 1), Byte(hex, 3), Byte(hex, 5));

        static byte Byte(string hex, int at) => byte.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber);
    }

    private static readonly System.Buffers.SearchValues<char> HexDigits = System.Buffers.SearchValues.Create(
        "0123456789abcdefABCDEF"
    );

    /// <summary>The colour as CSS writes it, lower case.</summary>
    public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

    /// <summary>The relative luminance of WCAG 2: 0 for black, 1 for white.</summary>
    public double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    /// <summary>The contrast ratio of WCAG 2 between two colours: 1 (the same) to 21 (black on white).</summary>
    public static double Contrast(RgbColor a, RgbColor b)
    {
        var (light, dark) = a.Luminance >= b.Luminance ? (a, b) : (b, a);
        return (light.Luminance + 0.05) / (dark.Luminance + 0.05);
    }

    /// <summary>This colour moved towards <paramref name="other"/> by <paramref name="amount"/> (0 to 1).</summary>
    public RgbColor Towards(RgbColor other, double amount) =>
        new(Mix(R, other.R, amount), Mix(G, other.G, amount), Mix(B, other.B, amount));

    private static byte Mix(byte from, byte to, double amount) =>
        (byte)Math.Round(from + (to - from) * amount, MidpointRounding.AwayFromZero);

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
