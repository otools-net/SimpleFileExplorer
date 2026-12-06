using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Timeline;

/// <summary>
/// The timeline's counts per month and "on this day" (agents/docs/features/timeline.md): what the index knows of the
/// dates pictures and videos were taken (<see cref="FileEntry.TakenAt"/>, the camera's clock), read through the search's
/// scope so that folder rules, hidden tags and the search's terms apply as when listing them.
/// </summary>
public sealed class TimelineService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    FileSearchService search,
    TimelineCounts counts
)
{
    /// <summary>The most earlier years "on this day" gives, newest first.</summary>
    public const int MaxYears = 30;

    /// <summary>The most pictures and videos "on this day" gives of one year.</summary>
    public const int MaxPerYear = 24;

    /// <summary>
    /// The pictures and videos of the scope of <paramref name="ask"/> (its query, folder, folder rules and account)
    /// counted per month taken, newest first, and those without a date; null when its folder is not valid.
    /// </summary>
    public async Task<TimelineBuckets?> BucketsAsync(SearchAsk ask, CancellationToken cancellationToken)
    {
        if (!paths.TryResolve(ask.Folder, out var directory))
            return null;
        var key = string.Join('\n', "months", directory, ask.Query, ask.Visible?.Key, ask.Account, ask.PlaybackAccount);
        return await counts.GetAsync(key, () => CountMonthsAsync(ask, directory, cancellationToken));
    }

    /// <summary>
    /// The pictures and videos taken on the month and day of <paramref name="date"/> in the years before it, grouped
    /// by year (newest first), those folder rules show (<paramref name="ask"/>'s other values are ignored but its
    /// folder rules and account). On 28 February of a year that has no 29th, the 29ths of leap years come too.
    /// </summary>
    public async Task<OnThisDay> OnThisDayAsync(DateOnly date, SearchAsk ask, CancellationToken cancellationToken)
    {
        var key = string.Join(
            '\n',
            "day",
            date.ToString("O", CultureInfo.InvariantCulture),
            ask.Visible?.Key,
            ask.Account,
            ask.PlaybackAccount
        );
        return await counts.GetAsync(key, () => ReadDayAsync(date, ask, cancellationToken));
    }

    private async Task<TimelineBuckets> CountMonthsAsync(
        SearchAsk ask,
        string directory,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var files = search.PicturesAndVideos(db, graph, ask, directory);
        var months = await files
            .Where(f => f.TakenAt != null)
            .GroupBy(f => new { f.TakenAt!.Value.Year, f.TakenAt!.Value.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);
        var undated = await files.CountAsync(f => f.TakenAt == null, cancellationToken);
        return new TimelineBuckets(
            [
                .. months
                    .OrderByDescending(m => m.Year)
                    .ThenByDescending(m => m.Month)
                    .Select(m => new TimelineMonth(m.Year, m.Month, m.Count, MonthCursor(m.Year, m.Month))),
            ],
            undated,
            UndatedCursor
        );
    }

    /// <summary>
    /// The cursor of the search sorted by date taken, newest first, that starts with <paramref name="month"/>: "after"
    /// its last instant (with the library's top as the path: every file's path comes after it, so files taken at that
    /// very instant are not passed).
    /// </summary>
    private static string MonthCursor(int year, int month)
    {
        var end =
            year == DateTime.MaxValue.Year && month == 12
                ? DateTime.MaxValue.Ticks
                : new DateTime(year, month, 1).AddMonths(1).Ticks - 1;
        return $"{end.ToString(CultureInfo.InvariantCulture)}/";
    }

    /// <summary>The cursor of the files without a date: the library's top, in the second part of the sort.</summary>
    private const string UndatedCursor = "/";

    private async Task<OnThisDay> ReadDayAsync(DateOnly date, SearchAsk ask, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var (first, last) = MonthDays(date);
        var before = new DateTime(date.Year, 1, 1);
        var files = search
            .PicturesAndVideos(db, graph, ask with { Query = null, Folder = null }, paths.Root)
            .Where(f => f.TakenMonthDay >= first && f.TakenMonthDay <= last && f.TakenAt < before);
        var years = await files
            .GroupBy(f => f.TakenAt!.Value.Year)
            .Select(g => new { Year = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Year)
            .Take(MaxYears)
            .ToListAsync(cancellationToken);

        var found = new List<OnThisDayYear>(years.Count);
        foreach (var year in years)
        {
            var start = new DateTime(year.Year, 1, 1);
            var end = start.AddYears(1);
            var ordered = files
                .Where(f => f.TakenAt >= start && f.TakenAt < end)
                .OrderBy(f => f.TakenAt)
                .ThenBy(f => f.FullName);
            var items = await search.ItemsAsync(ordered, MaxPerYear, graph, cancellationToken);
            found.Add(new OnThisDayYear(year.Year, year.Count, items));
        }
        return new OnThisDay(date.Month, date.Day, found);
    }

    /// <summary>
    /// The <see cref="FileEntry.TakenMonthDay"/> values of <paramref name="date"/>: its own, and 29 February with
    /// 28 February in a year without one.
    /// </summary>
    private static (int First, int Last) MonthDays(DateOnly date)
    {
        var day = date.Month * 100 + date.Day;
        return date is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(date.Year) ? (day, day + 1) : (day, day);
    }
}
