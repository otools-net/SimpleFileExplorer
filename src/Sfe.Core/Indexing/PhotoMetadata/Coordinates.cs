using System.Globalization;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// GPS positions in the text forms metadata uses: ISO 6709 (QuickTime, "+38.7140-009.1393+012.000/") and XMP's
/// "DDD,MM.mmmK" / "DDD,MM,SSK".
/// </summary>
internal static partial class Coordinates
{
    /// <summary>
    /// A real position: within range, and not exactly 0,0, which cameras write when they had no fix.
    /// </summary>
    public static bool IsPlausible(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 && (latitude != 0 || longitude != 0);

    /// <summary>
    /// An ISO 6709 point: decimal degrees ("+38.7140-009.1393"), or degrees and minutes ("+3842.84-00908.36") or
    /// degrees, minutes and seconds ("+384250-0090821") told by the number of digits before the point.
    /// </summary>
    public static (double Latitude, double Longitude)? FromIso6709(string? value)
    {
        var match = Iso6709().Match(value?.Trim() ?? string.Empty);
        if (!match.Success)
            return null;
        if (Iso6709Part(match.Groups[1].Value, 2) is not { } latitude)
            return null;
        if (Iso6709Part(match.Groups[2].Value, 3) is not { } longitude)
            return null;
        return (latitude, longitude);
    }

    /// <summary>One XMP GPS coordinate ("38,42.840N", "9,8,21.6W"); null when it isn't one.</summary>
    public static double? FromXmp(string? value)
    {
        var match = XmpCoordinate().Match(value?.Trim() ?? string.Empty);
        if (!match.Success)
            return null;
        var degrees = Number(match.Groups["degrees"].Value);
        var minutes = Number(match.Groups["minutes"].Value);
        var seconds = match.Groups["seconds"].Success ? Number(match.Groups["seconds"].Value) : 0;
        var total = degrees + minutes / 60 + seconds / 3600;
        return match.Groups["hemisphere"].Value.ToUpperInvariant() is "S" or "W" ? -total : total;
    }

    /// <param name="part">Sign and digits ("+3842.84").</param>
    /// <param name="degreeDigits">Digits of whole degrees: 2 for a latitude, 3 for a longitude.</param>
    private static double? Iso6709Part(string part, int degreeDigits)
    {
        var sign = part[0] == '-' ? -1 : 1;
        var digits = part[1..];
        var whole = digits.IndexOf('.') is var dot and >= 0 ? dot : digits.Length;
        // Whole degrees, then minutes, then seconds; the last one carries the fraction.
        var unitsAfterDegrees = (whole - degreeDigits) / 2;
        if (whole < degreeDigits || (whole - degreeDigits) % 2 != 0 || unitsAfterDegrees > 2)
            return null;
        var degrees = Number(digits[..degreeDigits]);
        var value = unitsAfterDegrees switch
        {
            0 => Number(digits),
            1 => degrees + Number(digits[degreeDigits..]) / 60,
            _ => degrees
                + Number(digits[degreeDigits..(degreeDigits + 2)]) / 60
                + Number(digits[(degreeDigits + 2)..]) / 3600,
        };
        return sign * value;
    }

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^([+-]\d+(?:\.\d+)?)([+-]\d+(?:\.\d+)?)")]
    private static partial Regex Iso6709();

    /// <summary>Degrees, minutes (with a fraction, or whole and followed by seconds), then N, S, E or W.</summary>
    [GeneratedRegex(
        @"^(?<degrees>\d{1,3}),(?<minutes>\d{1,2}(?:\.\d+)?)(?:,(?<seconds>\d{1,2}(?:\.\d+)?))?"
            + "(?<hemisphere>[NSEWnsew])$"
    )]
    private static partial Regex XmpCoordinate();
}
