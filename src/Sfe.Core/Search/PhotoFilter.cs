using System.Globalization;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A term of the details read from pictures and videos (agents/docs/features/photo-details.md): <c>taken:2024-07</c>
/// (<see cref="TakenPeriod"/>), <c>camera:"X100V"</c> (make or model), <c>iso:&gt;3200</c>, <c>gps:yes</c> /
/// <c>gps:no</c>.
/// </summary>
/// <param name="Term">What the term compares; the other members are those of its kind.</param>
public sealed partial record PhotoFilter(PhotoTerm Term)
{
    /// <summary>Date taken term.</summary>
    public const string TakenPrefix = "taken:";

    /// <summary>Camera term.</summary>
    public const string CameraPrefix = "camera:";

    /// <summary>Sensitivity term.</summary>
    public const string IsoPrefix = "iso:";

    /// <summary>Location term.</summary>
    public const string GpsPrefix = "gps:";

    private static readonly (string Prefix, PhotoTerm Term)[] Prefixes =
    [
        (TakenPrefix, PhotoTerm.Taken),
        (CameraPrefix, PhotoTerm.Camera),
        (IsoPrefix, PhotoTerm.Iso),
        (GpsPrefix, PhotoTerm.Gps),
    ];

    /// <summary>The dates of a <c>taken:</c> term.</summary>
    public TakenPeriod? Taken { get; init; }

    /// <summary>The text a <c>camera:</c> term looks for, without its quotes.</summary>
    public string Camera { get; init; } = string.Empty;

    /// <summary>How an <c>iso:</c> term compares (<see cref="SizeComparison.Equal"/> without an operator).</summary>
    public SizeComparison Comparison { get; init; } = SizeComparison.Equal;

    /// <summary>The sensitivity of an <c>iso:</c> term.</summary>
    public int Iso { get; init; }

    /// <summary><c>gps:yes</c> (true) or <c>gps:no</c>.</summary>
    public bool Located { get; init; }

    /// <summary>
    /// The token is a <c>taken:</c>, <c>camera:</c>, <c>iso:</c> or <c>gps:</c> term, well-formed or not.
    /// </summary>
    public static bool IsPhotoTerm(string token) =>
        Prefixes.Any(p => token.StartsWith(p.Prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads a photo details term (the prefix included).</summary>
    /// <returns>false when the token is not one, or is malformed (<c>taken:July</c>, <c>iso:high</c>,
    /// <c>camera:</c>).</returns>
    public static bool TryParse(string token, out PhotoFilter filter)
    {
        var (prefix, term) = Prefixes.FirstOrDefault(p =>
            token.StartsWith(p.Prefix, StringComparison.OrdinalIgnoreCase)
        );
        var value = prefix is null ? string.Empty : token[prefix.Length..];
        var read = prefix is null
            ? null
            : term switch
            {
                PhotoTerm.Taken => ReadTaken(value),
                PhotoTerm.Camera => ReadCamera(value),
                PhotoTerm.Iso => ReadIso(value),
                _ => ReadGps(value),
            };
        filter = read!;
        return read is not null;
    }

    private static PhotoFilter? ReadTaken(string value) =>
        TakenPeriod.TryParse(value, out var period) ? new PhotoFilter(PhotoTerm.Taken) { Taken = period } : null;

    private static PhotoFilter? ReadCamera(string value) =>
        value.Replace("\"", string.Empty).Trim() is { Length: > 0 } camera
            ? new PhotoFilter(PhotoTerm.Camera) { Camera = camera }
            : null;

    private static PhotoFilter? ReadIso(string value)
    {
        var match = IsoPattern().Match(value);
        if (!match.Success)
            return null;
        var comparison = match.Groups["op"].Value switch
        {
            "<" => SizeComparison.LessThan,
            "<=" => SizeComparison.LessThanOrEqual,
            ">" => SizeComparison.GreaterThan,
            ">=" => SizeComparison.GreaterThanOrEqual,
            _ => SizeComparison.Equal,
        };
        var iso = int.Parse(match.Groups["iso"].Value, CultureInfo.InvariantCulture);
        return new PhotoFilter(PhotoTerm.Iso) { Comparison = comparison, Iso = iso };
    }

    private static PhotoFilter? ReadGps(string value) =>
        value.ToLowerInvariant() switch
        {
            "yes" => new PhotoFilter(PhotoTerm.Gps) { Located = true },
            "no" => new PhotoFilter(PhotoTerm.Gps) { Located = false },
            _ => null,
        };

    // Up to 9 digits: an int. [0-9], not \d (other scripts' digits).
    [GeneratedRegex("^(?<op><=|>=|<|>|=)?(?<iso>[0-9]{1,9})$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoPattern();
}
