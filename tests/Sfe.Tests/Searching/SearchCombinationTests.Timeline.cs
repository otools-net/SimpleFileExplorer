using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Timeline;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The timeline (agents/docs/features/timeline.md): counts per month taken, the cursors that start a page at a month,
/// "on this day" and the month-and-day column it seeks on. Photo details of the fixture:
/// <see cref="SetPhotoDetailsAsync"/>.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    public async Task TheTimelineCountsThePicturesAndVideosOfEachMonthNewestFirst()
    {
        var buckets = await BucketsAsync(new SearchAsk { Limit = 1 });

        CollectionAssert.AreEqual(
            new[] { "2024-07: 2", "2020-08: 1" },
            buckets.Months.Select(m => $"{m.Year}-{m.Month:00}: {m.Count}").ToArray()
        );
        Assert.AreEqual(1, buckets.Undated, "Episode 10.mkv; text files are not counted");
    }

    [TestMethod]
    public async Task TheTimelineOfASearchOrAFolderCountsItsFilesOnly()
    {
        var search = await BucketsAsync(new SearchAsk { Query = "camera:fuji", Limit = 1 });
        var folder = await BucketsAsync(new SearchAsk { Folder = "ChildDir", Limit = 1 });

        Assert.AreEqual("2024-07: 1", string.Join(",", search.Months.Select(m => $"{m.Year}-{m.Month:00}: {m.Count}")));
        Assert.AreEqual(0, search.Undated);
        Assert.IsEmpty(folder.Months);
        Assert.AreEqual(0, folder.Undated);
        Assert.IsNull(
            await _services
                .Get<TimelineService>()
                .BucketsAsync(new SearchAsk { Folder = "../outside", Limit = 1 }, TestContext.CancellationToken)
        );
    }

    [TestMethod]
    public async Task EachMonthsCursorStartsAPageOfTheDateTakenSortAtThatMonth()
    {
        var buckets = await BucketsAsync(new SearchAsk { Limit = 1 });

        CollectionAssert.AreEqual(
            new[] { Episode2, Photo, Holiday, Episode10 },
            await TimelinePageAsync(buckets.Months[0].After)
        );
        CollectionAssert.AreEqual(new[] { Holiday, Episode10 }, await TimelinePageAsync(buckets.Months[1].After));
        CollectionAssert.AreEqual(new[] { Episode10 }, await TimelinePageAsync(buckets.UndatedAfter));
    }

    [TestMethod]
    public async Task SearchResultsAndListedFilesCarryTheirDateTaken()
    {
        var results = await _services
            .Get<FileSearchService>()
            .SearchAsync(new SearchAsk { Query = "photo", Limit = 10 }, TestContext.CancellationToken);
        var listed = await _services
            .Get<Core.Tagging.TagService>()
            .AttachIndexDataAsync(
                [new LibraryItem("photo.jpg", Photo, ItemKind.Image, ".jpg", 3, DateTimeOffset.Now)],
                TestContext.CancellationToken
            );

        Assert.AreEqual(new DateTime(2024, 7, 14, 18, 30, 0), results!.Items.Single().TakenAt);
        Assert.AreEqual(new DateTime(2024, 7, 14, 18, 30, 0), listed.Single().TakenAt);
    }

    [TestMethod]
    public async Task TheMonthAndDayTakenIsComputedByTheDatabase()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        var days = await db
            .Files.Where(f => f.TakenMonthDay != null)
            .Select(f => f.TakenMonthDay)
            .ToListAsync(TestContext.CancellationToken);

        CollectionAssert.AreEquivalent(new int?[] { 714, 801, 731 }, days);
    }

    [TestMethod]
    public async Task OnThisDayFindsTheFilesOfThatDayInEarlierYearsOnly()
    {
        var day = await OnThisDayAsync(new DateOnly(2026, 7, 14));
        var sameYear = await OnThisDayAsync(new DateOnly(2024, 7, 14));
        var august = await OnThisDayAsync(new DateOnly(2030, 8, 1));

        Assert.AreEqual(714, day.Month * 100 + day.Day);
        Assert.AreEqual("2024: photo.jpg", Describe(day));
        Assert.IsEmpty(sameYear.Years, "Not the year asked about");
        Assert.AreEqual("2020: Holiday 2020.mp4", Describe(august));
    }

    [TestMethod]
    public async Task OnThe28thOfFebruaryOfACommonYearTheLeapDayCountsToo()
    {
        await SetTakenAsync(Episode10, new DateTime(2020, 2, 29, 12, 0, 0));

        Assert.AreEqual("2020: Episode 10.mkv", Describe(await OnThisDayAsync(new DateOnly(2023, 2, 28))));
        Assert.IsEmpty((await OnThisDayAsync(new DateOnly(2024, 2, 28))).Years, "2024 has its own 29th");
        Assert.AreEqual("2020: Episode 10.mkv", Describe(await OnThisDayAsync(new DateOnly(2024, 2, 29))));
    }

    [TestMethod]
    public async Task TimelineCountsAreKeptUntilSfeChangesAFolder()
    {
        var before = await BucketsAsync(new SearchAsk { Limit = 1 });
        await SetTakenAsync(Episode10, new DateTime(2019, 5, 1));

        var kept = await BucketsAsync(new SearchAsk { Limit = 1 });
        _services.Get<LibraryBrowser>().Invalidate(_library.FullPath("Media"));
        var counted = await BucketsAsync(new SearchAsk { Limit = 1 });

        Assert.AreSame(before, kept);
        Assert.AreEqual(0, counted.Undated);
        Assert.AreEqual("2019-05", $"{counted.Months[^1].Year}-{counted.Months[^1].Month:00}");
    }

    private async Task<TimelineBuckets> BucketsAsync(SearchAsk ask) =>
        (await _services.Get<TimelineService>().BucketsAsync(ask, TestContext.CancellationToken))!;

    private Task<OnThisDay> OnThisDayAsync(DateOnly date) =>
        _services
            .Get<TimelineService>()
            .OnThisDayAsync(date, new SearchAsk { Limit = 1 }, TestContext.CancellationToken);

    private async Task<string[]> TimelinePageAsync(string after)
    {
        var page = await _services
            .Get<FileSearchService>()
            .SearchAsync(
                new SearchAsk
                {
                    After = after,
                    Limit = 10,
                    Order = new ListingOrder(SortField.Taken, true),
                    PicturesAndVideos = true,
                },
                TestContext.CancellationToken
            );
        return [.. page!.Items.Select(i => i.Path)];
    }

    private static string Describe(OnThisDay day) =>
        string.Join("; ", day.Years.Select(y => $"{y.Year}: {string.Join(", ", y.Items.Select(i => i.Name))}"));

    private async Task SetTakenAsync(string path, DateTime taken)
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        var fullName = _library.FullPath(path);
        await db
            .Files.Where(f => f.FullName == fullName)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.TakenAt, taken), TestContext.CancellationToken);
    }
}
