using System.Globalization;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A term of the tags read from audio files (agents/docs/features/music-tags.md): <c>artist:"Nina Simone"</c> (the
/// artist or the album's artist), <c>album:blue</c>, <c>genre:jazz</c> (text within, case ignored), <c>year:1994</c>,
/// <c>year:&lt;2000</c>, <c>year:1990..1999</c>.
/// </summary>
/// <param name="Term">What the term compares; the other members are those of its kind.</param>
public sealed partial record MusicFilter(MusicTerm Term)
{
    /// <summary>Artist term.</summary>
    public const string ArtistPrefix = "artist:";

    /// <summary>Album term.</summary>
    public const string AlbumPrefix = "album:";

    /// <summary>Genre term.</summary>
    public const string GenrePrefix = "genre:";

    /// <summary>Year term.</summary>
    public const string YearPrefix = "year:";

    private static readonly (string Prefix, MusicTerm Term)[] Prefixes =
    [
        (ArtistPrefix, MusicTerm.Artist),
        (AlbumPrefix, MusicTerm.Album),
        (GenrePrefix, MusicTerm.Genre),
        (YearPrefix, MusicTerm.Year),
    ];

    /// <summary>The text of an <c>artist:</c>, <c>album:</c> or <c>genre:</c> term, without its quotes.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>The first year of a <c>year:</c> term; null when it has no start (<c>year:&lt;2000</c>).</summary>
    public int? FromYear { get; init; }

    /// <summary>The last year of a <c>year:</c> term; null when it has no end (<c>year:&gt;=2000</c>).</summary>
    public int? ToYear { get; init; }

    /// <summary>
    /// The token is an <c>artist:</c>, <c>album:</c>, <c>genre:</c> or <c>year:</c> term, well-formed or not.
    /// </summary>
    public static bool IsMusicTerm(string token) =>
        Prefixes.Any(p => token.StartsWith(p.Prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads a music term (the prefix included).</summary>
    /// <returns>false when the token is not one, or is malformed (<c>artist:</c>, <c>year:soon</c>).</returns>
    public static bool TryParse(string token, out MusicFilter filter)
    {
        var (prefix, term) = Prefixes.FirstOrDefault(p =>
            token.StartsWith(p.Prefix, StringComparison.OrdinalIgnoreCase)
        );
        var value = prefix is null ? string.Empty : token[prefix.Length..];
        var read =
            prefix is null ? null
            : term == MusicTerm.Year ? ReadYear(value)
            : ReadText(term, value);
        filter = read!;
        return read is not null;
    }

    private static MusicFilter? ReadText(MusicTerm term, string value) =>
        value.Replace("\"", string.Empty).Trim() is { Length: > 0 } text ? new MusicFilter(term) { Text = text } : null;

    /// <summary>A year, a comparison with one, or a range of years (<c>1990..1999</c>, both included).</summary>
    private static MusicFilter? ReadYear(string value)
    {
        var range = YearRange().Match(value);
        if (range.Success)
        {
            var (from, to) = (Year(range.Groups["from"]), Year(range.Groups["to"]));
            return from <= to ? new MusicFilter(MusicTerm.Year) { FromYear = from, ToYear = to } : null;
        }

        var match = YearComparison().Match(value);
        if (!match.Success)
            return null;
        var year = Year(match.Groups["year"]);
        return match.Groups["op"].Value switch
        {
            "<" => new MusicFilter(MusicTerm.Year) { ToYear = year - 1 },
            "<=" => new MusicFilter(MusicTerm.Year) { ToYear = year },
            ">" => new MusicFilter(MusicTerm.Year) { FromYear = year + 1 },
            ">=" => new MusicFilter(MusicTerm.Year) { FromYear = year },
            _ => new MusicFilter(MusicTerm.Year) { FromYear = year, ToYear = year },
        };
    }

    private static int Year(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);

    // [0-9], not \d (other scripts' digits); four digits at most: a year.
    [GeneratedRegex("^(?<op><=|>=|<|>|=)?(?<year>[0-9]{1,4})$", RegexOptions.CultureInvariant)]
    private static partial Regex YearComparison();

    [GeneratedRegex(@"^(?<from>[0-9]{1,4})\.\.(?<to>[0-9]{1,4})$", RegexOptions.CultureInvariant)]
    private static partial Regex YearRange();
}
