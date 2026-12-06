using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Timeline;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The timeline's counts per month and "on this day" (agents/docs/features/timeline.md); the timeline's pages are
/// those of <c>GET search</c> sorted by date taken.
/// </summary>
internal static class TimelineEndpoints
{
    private const string GetTimelineDescription = """
        Counts the pictures and videos of a folder and everything below it (`path`), or of a search there (`q`, the
        syntax of `/search`), per month they were taken (the camera's clock), newest month first, and those without
        a date taken. Each month's `after` is the cursor of `/search` with `sort=taken&desc=true` and
        `picturesAndVideos=true` whose first page starts with that month; `undatedAfter` starts with the files
        without a date. Counts are kept up to a minute.
        """;

    private const string GetOnThisDayDescription = """
        The pictures and videos of the library taken on the month and day of `date` (`yyyy-MM-dd`, the caller's
        today; the server's today when left out) in earlier years, grouped by year, newest year first: up to 30
        years and the first 24 of each year in the order they were taken, with each year's count. On 28 February
        of a year without a 29th, the 29ths of leap years come too.
        """;

    /// <summary>Maps the timeline's routes.</summary>
    internal static void MapTimeline(RouteGroupBuilder api)
    {
        api.MapGet("/timeline", BucketsAsync)
            .RequireRateLimiting(RequestLimits.Search)
            .RequireRight(Rights.Browse)
            .FolderScoped("404 for a scope the subject doesn't see; only the files it sees are counted")
            .WithName("GetTimeline")
            .WithTags("Library")
            .WithSummary("How many pictures and videos were taken each month.")
            .WithDescription(GetTimelineDescription);

        api.MapGet("/timeline/on-this-day", OnThisDayAsync)
            .RequireRateLimiting(RequestLimits.Search)
            .RequireRight(Rights.Browse)
            .FolderScoped("only the files the subject sees")
            .WithName("GetOnThisDay")
            .WithTags("Library")
            .WithSummary("The pictures and videos taken on this day in earlier years.")
            .WithDescription(GetOnThisDayDescription);
    }

    private static async Task<Results<Ok<TimelineBuckets>, NotFound>> BucketsAsync(
        TimelineService timeline,
        [AsParameters] LibraryRequest library,
        [AsParameters] TimelineQuery query,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, _, _, _) = library;
        var state = await current.GetAsync();
        if (state.At(paths, query.Path) is not { IsVisible: true })
            return TypedResults.NotFound();
        var ask = new SearchAsk
        {
            Query = query.Q,
            Folder = query.Path,
            Limit = 1,
            Visible = state.Visible(),
            Account = state.FavouritesAccount(),
            PlaybackAccount = state.PlaybackAccount(),
        };
        var buckets = await timeline.BucketsAsync(ask, cancellationToken);
        return buckets is null ? TypedResults.NotFound() : TypedResults.Ok(buckets);
    }

    private static async Task<Results<Ok<OnThisDay>, ValidationProblem>> OnThisDayAsync(
        TimelineService timeline,
        AccountMarks marks,
        [AsParameters] LibraryRequest library,
        [AsParameters] OnThisDayQuery query,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, current, _, _, loggerFactory, _) = library;
        if (DateOf(query.Date) is not { } date)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["date"] = ["A date written yyyy-MM-dd."] }
            );
        }

        var state = await current.GetAsync();
        var ask = new SearchAsk
        {
            Limit = 1,
            Visible = state.Visible(),
            Account = state.FavouritesAccount(),
            PlaybackAccount = state.PlaybackAccount(),
        };
        var day = await timeline.OnThisDayAsync(date, ask, cancellationToken);
        var logger = loggerFactory.CreateLogger(typeof(LibraryEndpoints));
        var years = new List<OnThisDayYear>(day.Years.Count);
        foreach (var year in day.Years)
        {
            var seen = state.Seen(paths, year.Items);
            var items = await ListingMarks.AttachAsync(marks, state, seen, logger, cancellationToken);
            years.Add(year with { Items = items });
        }
        return TypedResults.Ok(day with { Years = years });
    }

    /// <summary>The day asked about; today on the server's clock when none is given; null when not a date.</summary>
    private static DateOnly? DateOf(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return DateOnly.FromDateTime(DateTime.Now);
        return DateOnly.TryParseExact(
            text,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date
        )
            ? date
            : null;
    }
}
