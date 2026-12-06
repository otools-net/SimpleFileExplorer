using System.Globalization;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The times a <c>taken:</c> term covers, from <see cref="From"/> (included) to <see cref="Until"/> (left out), on the
/// camera's clock (<see cref="Data.FileEntry.TakenAt"/> is the local time where the picture was taken, so no zone
/// enters the comparison). A date is a year (<c>2024</c>), a month (<c>2024-07</c>) or a day (<c>2024-07-01</c>):
/// alone it is that whole period; with an operator, compared with it (<c>&lt;2024</c> before it starts,
/// <c>&lt;=2024</c> before it ends, <c>&gt;2024</c> after it ends, <c>&gt;=2024</c> from its start); two dates joined
/// by <c>..</c> run from the first one's start to the second one's end.
/// </summary>
/// <param name="From">The first time covered; null: from the earliest.</param>
/// <param name="Until">The first time after the period; null: to the latest.</param>
public sealed partial record TakenPeriod(DateTime? From, DateTime? Until)
{
    /// <summary>Between the two dates of a range.</summary>
    public const string RangeSeparator = "..";

    /// <summary>Reads the value of a <c>taken:</c> term (without its prefix).</summary>
    /// <returns>false when it is malformed: not a date, a day that doesn't exist, a range that ends before it
    /// starts.</returns>
    public static bool TryParse(string value, out TakenPeriod period)
    {
        period = null!;
        var range = value.IndexOf(RangeSeparator, StringComparison.Ordinal);
        if (range >= 0)
        {
            if (
                !TryReadDate(value[..range], out var first, out _)
                || !TryReadDate(value[(range + RangeSeparator.Length)..], out _, out var last)
                || last <= first
            )
            {
                return false;
            }
            period = new TakenPeriod(first, last);
            return true;
        }

        var match = OperatorPattern().Match(value);
        if (!TryReadDate(match.Groups["date"].Value, out var start, out var end))
            return false;
        period = match.Groups["op"].Value switch
        {
            "<" => new TakenPeriod(null, start),
            "<=" => new TakenPeriod(null, end),
            ">" => new TakenPeriod(end, null),
            ">=" => new TakenPeriod(start, null),
            _ => new TakenPeriod(start, end),
        };
        return true;
    }

    /// <summary>The start of a year, month or day, and the start of the next one.</summary>
    private static bool TryReadDate(string text, out DateTime start, out DateTime end)
    {
        start = end = default;
        var match = DatePattern().Match(text);
        if (!match.Success)
            return false;
        var year = Number(match.Groups["year"]);
        var month = match.Groups["month"].Success ? Number(match.Groups["month"]) : 1;
        var day = match.Groups["day"].Success ? Number(match.Groups["day"]) : 1;
        // Year 9999 has no next year: refused rather than read to DateTime's end.
        if (year is < 1 or > 9998 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            return false;

        start = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
        end =
            match.Groups["day"].Success ? start.AddDays(1)
            : match.Groups["month"].Success ? start.AddMonths(1)
            : start.AddYears(1);
        return true;
    }

    private static int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);

    // [0-9], not \d: \d also takes other scripts' digits, which int.Parse refuses.
    [GeneratedRegex(
        "^(?<year>[0-9]{4})(?:-(?<month>[0-9]{1,2})(?:-(?<day>[0-9]{1,2}))?)?$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex DatePattern();

    [GeneratedRegex("^(?<op><=|>=|<|>|=)?(?<date>.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex OperatorPattern();
}
