namespace Otools.Net.Sfe.Core.Search;

/// <summary>The size of a file compared to a number of bytes (<c>s:</c>).</summary>
/// <param name="Comparison">How the size is compared with <paramref name="Bytes"/>.</param>
/// <param name="Bytes">The size the term names, in bytes.</param>
/// <param name="Tolerance">Bytes either side of <paramref name="Bytes"/> for
/// <see cref="SizeComparison.Approximately"/>.</param>
public sealed record SizeFilter(SizeComparison Comparison, long Bytes, long Tolerance = 0)
{
    private const long Kb = 1024;

    /// <summary>
    /// Reads the value of an <c>s:</c> term (<c>&lt;10mb</c>, <c>&gt;=1gb</c>, <c>700mb</c>); without an operator, the
    /// size is about the one typed, rounded to its unit.
    /// </summary>
    /// <returns>false when the value is not a size.</returns>
    public static bool TryParse(string value, out SizeFilter filter)
    {
        filter = null!;
        var match = SearchQuery.MatchSize(value);
        if (!match.Success)
            return false;

        var unit = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "b" => 1L,
            "kb" => Kb,
            "gb" => Kb * Kb * Kb,
            "tb" => Kb * Kb * Kb * Kb,
            _ => Kb * Kb,
        };
        var bytes = (long)Math.Round(SearchQuery.ParseNumber(match.Groups["num"].Value) * unit);
        var comparison = match.Groups["op"].Value switch
        {
            "<" => SizeComparison.LessThan,
            "<=" => SizeComparison.LessThanOrEqual,
            ">" => SizeComparison.GreaterThan,
            ">=" => SizeComparison.GreaterThanOrEqual,
            "=" => SizeComparison.Equal,
            _ => SizeComparison.Approximately,
        };

        // "s:700mb" means "about 700 MB": anything that rounds to it in the requested unit.
        filter = new SizeFilter(comparison, bytes, comparison == SizeComparison.Approximately ? unit / 2 : 0);
        return true;
    }
}
