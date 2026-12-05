using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A term of the searching account's favourites (<c>fav:yes</c>, <c>fav:no</c>) or of the files' ratings
/// (<c>rating:4</c>, <c>rating:&gt;=4</c>, <c>rating:none</c>).
/// </summary>
/// <param name="Favourite">True for a <c>fav:</c> term; false for a <c>rating:</c> term.</param>
/// <param name="Comparison">How the rating is compared with <paramref name="Stars"/>:
/// <see cref="SizeComparison.Equal"/> without an operator.</param>
/// <param name="Stars">The stars the term names; 0 for <c>rating:none</c>. For <c>fav:</c>, 1 for yes and 0 for
/// no.</param>
public sealed partial record MarkFilter(bool Favourite, SizeComparison Comparison, int Stars)
{
    /// <summary>Favourites term.</summary>
    public const string FavouritePrefix = "fav:";

    /// <summary>Rating term.</summary>
    public const string RatingPrefix = "rating:";

    /// <summary>The token is a <c>fav:</c> or <c>rating:</c> term, well-formed or not.</summary>
    public static bool IsMarkTerm(string token) =>
        token.StartsWith(FavouritePrefix, StringComparison.OrdinalIgnoreCase)
        || token.StartsWith(RatingPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a <c>fav:</c> or <c>rating:</c> term (the prefix included).</summary>
    /// <returns>false when the token is not one, or is malformed (<c>fav:maybe</c>, <c>rating:9</c>).</returns>
    public static bool TryParse(string token, out MarkFilter filter)
    {
        filter = null!;
        if (token.StartsWith(FavouritePrefix, StringComparison.OrdinalIgnoreCase))
            return TryParseFavourite(token[FavouritePrefix.Length..], out filter);
        if (token.StartsWith(RatingPrefix, StringComparison.OrdinalIgnoreCase))
            return TryParseRating(token[RatingPrefix.Length..], out filter);
        return false;
    }

    private static bool TryParseFavourite(string value, out MarkFilter filter)
    {
        int? wanted = value.ToLowerInvariant() switch
        {
            "yes" => 1,
            "no" => 0,
            _ => null,
        };
        filter = new MarkFilter(true, SizeComparison.Equal, wanted ?? 0);
        return wanted is not null;
    }

    private static bool TryParseRating(string value, out MarkFilter filter)
    {
        filter = null!;
        if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            filter = new MarkFilter(false, SizeComparison.Equal, 0);
            return true;
        }

        var match = RatingPattern().Match(value);
        if (!match.Success)
            return false;
        var comparison = match.Groups["op"].Value switch
        {
            "<" => SizeComparison.LessThan,
            "<=" => SizeComparison.LessThanOrEqual,
            ">" => SizeComparison.GreaterThan,
            ">=" => SizeComparison.GreaterThanOrEqual,
            _ => SizeComparison.Equal,
        };
        filter = new MarkFilter(false, comparison, match.Groups["stars"].Value[0] - '0');
        return true;
    }

    // 0 to FileEntry.MaxRating stars.
    [GeneratedRegex("^(?<op><=|>=|<|>|=)?(?<stars>[0-5])$", RegexOptions.CultureInvariant)]
    private static partial Regex RatingPattern();
}
