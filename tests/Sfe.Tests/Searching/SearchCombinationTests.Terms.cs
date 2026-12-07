using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// Each kind of term alone and negated (<see cref="SearchCombinationTests"/>): names, kinds, exclusions, full paths,
/// size, resolution, duration, and the sorts by duration and resolution.
/// </summary>
public sealed partial class SearchCombinationTests
{
    /* Expected results are paths separated by '|', in any order; "" means no result. */

    [TestMethod]
    [DataRow("episode", Episode10 + "|" + Episode2)]
    [DataRow("EPISODE", Episode10 + "|" + Episode2)]
    [DataRow("episode 1", Episode10)]
    [DataRow("episode 10", Episode10)]
    [DataRow("afile1", ChildAFile1 + "|" + RepeatedAFile1)]
    [DataRow("holiday 2020", Holiday)]
    [DataRow("\"holiday 2020\"", Holiday)]
    [DataRow("\"2020 holiday\"", "")]
    [DataRow("2020 holiday", Holiday)]
    [DataRow("SFEnglish", Special + "/SFEnglish.con")]
    [DataRow("nothing-like-this", "")]
    public Task FindsByName(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("txt", "")]
    [DataRow("mkv", "")]
    [DataRow("e:mkv", Episode10 + "|" + Episode2)]
    [DataRow("e:.MKV", Episode10 + "|" + Episode2)]
    [DataRow("*.mkv", Episode10 + "|" + Episode2)]
    [DataRow("e:mkv e:jpg", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("e:mkv, e:jpg", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("e:con", "SpecialDir/SDEnglish.con|" + Special + "/SFEnglish.con")]
    [DataRow("e:avi", "")]
    public Task NameTermsIgnoreTheExtensionWhichHasItsOwnFilter(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("type:image", Photo)]
    [DataRow("type:VIDEO", Holiday + "|" + Episode2 + "|" + Episode10)]
    [DataRow("type:audio", "")]
    [DataRow("type:other", TextFiles + "|" + NoExtension + "|" + SDEnglish + "|" + SFEnglish)]
    [DataRow("type:image type:video", MediaFiles)]
    [DataRow("type:image, type:video", MediaFiles)]
    [DataRow("type:video episode", Episode2 + "|" + Episode10)]
    [DataRow("type:video -e:mkv", Holiday)]
    [DataRow("type:video -type:video", "")]
    [DataRow("type:other e:con", SDEnglish + "|" + SFEnglish)]
    [DataRow("type:image e:mkv", "")]
    [DataRow("holiday type:nothing", Holiday)]
    public Task FindsByKindOfFile(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow(SortField.Resolution, false, Episode2 + "|" + Holiday + "|" + Photo)]
    [DataRow(SortField.Resolution, true, Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow(SortField.Duration, false, Episode2 + "|" + Holiday)]
    [DataRow(SortField.Duration, true, Holiday + "|" + Episode2)]
    [DataRow(SortField.Rating, false, Holiday + "|" + Episode2 + "|" + Photo)]
    [DataRow(SortField.Rating, true, Photo + "|" + Episode2 + "|" + Holiday)]
    [DataRow(SortField.Taken, false, Holiday + "|" + Photo + "|" + Episode2)]
    [DataRow(SortField.Taken, true, Episode2 + "|" + Photo + "|" + Holiday)]
    [DataRow(SortField.Artist, false, RDFile1 + "|" + RepeatedRDFile1 + "|" + RDFile2)]
    [DataRow(SortField.Artist, true, RDFile2 + "|" + RepeatedRDFile1 + "|" + RDFile1)]
    public async Task SortsByMediaValuesWithUnknownValuesLast(SortField sort, bool descending, string known)
    {
        // Known values in order, then every other file (unknown or unreadable) by path, whichever the direction.
        var search = _services.Get<FileSearchService>();
        var all = (
            await search.SearchAsync(
                new SearchAsk
                {
                    Query = "",
                    Limit = 100,
                    Order = new(sort, descending),
                },
                TestContext.CancellationToken
            )
        )!.Items.Select(i => i.Path).ToArray();
        var expected = known.Split('|');
        CollectionAssert.AreEqual(expected, all.Take(expected.Length).ToArray());
        var rest = all.Skip(expected.Length).ToArray();
        var byPath = (
            await search.SearchAsync(new SearchAsk { Query = "", Limit = 100 }, TestContext.CancellationToken)
        )!.Items.Select(i => i.Path);
        CollectionAssert.AreEqual(byPath.Where(rest.Contains).ToArray(), rest);
        Assert.HasCount(20, all);
        CollectionAssert.Contains(rest, Episode10, "Unreadable (0) counts as unknown.");

        // Pages of every size give the same order, across the switch from known to unknown values too.
        foreach (var size in new[] { 1, 2, 3, 5 })
        {
            var paged = new List<string>();
            string? after = null;
            do
            {
                var page = (
                    await search.SearchAsync(
                        new SearchAsk
                        {
                            Query = "",
                            After = after,
                            Limit = size,
                            Order = new(sort, descending),
                        },
                        TestContext.CancellationToken
                    )
                )!;
                paged.AddRange(page.Items.Select(i => i.Path));
                after = page.Next;
            } while (after is not null);
            CollectionAssert.AreEqual(all, paged.ToArray(), $"Pages of {size}");
        }
    }

    [TestMethod]
    [DataRow("episode -10", Episode2)]
    [DataRow("episode -EPISODE", "")]
    [DataRow("afile -2", ChildAFile1 + "|" + RepeatedAFile1)]
    [DataRow("afile -1 -2", "")]
    [DataRow("rdfile -1", "RepeatedDir/RDFile2.txt|RepeatedDir/RepeatedDir/RDFile2.txt")]
    [DataRow("holiday -\"2020\"", "")]
    [DataRow("photo -nothing", Photo)]
    public Task ExcludesNames(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task AnExclusionAloneListsEverythingElse()
    {
        // RFile2 has a hidden tag: left out whatever the terms.
        CollectionAssert.AreEquivalent(
            new[]
            {
                "100%_done[1].txt",
                "SpecialDir/SDEnglish.con",
                "SpecialDir/SDEspañol",
                "SpecialDir/SDРусский.txt",
                Special + "/SFEnglish.con",
                Special + "/SFEspañol",
                Special + "/SFРусский.txt",
                Holiday,
                Episode10,
                Episode2,
                Photo,
            },
            await SearchPathsAsync("-file")
        );
    }

    [TestMethod]
    [DataRow("*RepeatedDir AFile", RepeatedAFile1 + "|" + RepeatedAFile2)]
    [DataRow("*childdir -repeateddir", ChildAFile1 + "|" + ChildAFile2)]
    [DataRow("*media -episode", Holiday + "|" + Photo)]
    [DataRow("*RepeatedDir RDFile1", "RepeatedDir/RDFile1.txt|RepeatedDir/RepeatedDir/RDFile1.txt")]
    [DataRow("*specialdir e:txt", "SpecialDir/SDРусский.txt|" + Special + "/SFРусский.txt")]
    [DataRow("RepeatedDir AFile", "")]
    [DataRow(
        "*childdir, *media e:jpg",
        ChildAFile1 + "|" + ChildAFile2 + "|" + RepeatedAFile1 + "|" + RepeatedAFile2 + "|" + Photo
    )]
    public Task LeadingStarMatchesTheWholePathInEveryAlternative(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("s:>1mb", Holiday)]
    [DataRow("s:>=5mb", Holiday)]
    [DataRow("s:>5mb", "")]
    [DataRow("s:5", Holiday)]
    [DataRow("s:5mb", Holiday)]
    [DataRow("s:=5242880b", Holiday)]
    [DataRow("s:>=200kb s:<=300kb", Episode10 + "|" + Episode2)]
    [DataRow("s:>200kb s:<300kb", "")]
    [DataRow("s:>200kb", Holiday + "|" + Episode10)]
    [DataRow("s:=3kb", Photo)]
    [DataRow("s:3kb", Photo)]
    [DataRow("s:>1kb s:<1mb", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("s:>1kb s:<1mb -episode", Photo)]
    [DataRow("s:<1mb e:mkv", Episode10 + "|" + Episode2)]
    [DataRow("s:<1kb *media", "")]
    [DataRow("photo s:big", Photo)]
    public Task FiltersBySize(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("w:>=1920", Photo + "|" + Holiday)]
    [DataRow("w:1920", Holiday)]
    [DataRow("W:=1280", Episode2)]
    [DataRow("w:>4032", "")]
    [DataRow("h:<1080", Episode2)]
    [DataRow("h:<=1080", Holiday + "|" + Episode2)]
    [DataRow("r:>720x1024", Photo + "|" + Holiday)]
    [DataRow("r:1920x1080", Holiday)]
    [DataRow("r:>=1920X1080", Photo + "|" + Holiday)]
    [DataRow("r:<1920x1080", Episode2)]
    [DataRow("r:<=1920x1080", Holiday + "|" + Episode2)]
    [DataRow("w:>2000, h:720", Photo + "|" + Episode2)]
    [DataRow("episode w:>0", Episode2)]
    [DataRow("e:mp4 h:>=1080", Holiday)]
    [DataRow("*media w:<2000 -holiday", Episode2)]
    [DataRow("photo w:big", Photo)]
    [DataRow("holiday r:1920", Holiday)]
    [DataRow("w:<1", "")]
    public Task FiltersByResolution(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("d:>1h", Holiday)]
    [DataRow("D:>=25m", Holiday + "|" + Episode2)]
    [DataRow("d:25", Episode2)]
    [DataRow("d:1500s", Episode2)]
    [DataRow("d:=25:00", Episode2)]
    [DataRow("d:1.5h", Holiday)]
    [DataRow("d:1:30:00", Holiday)]
    [DataRow("d:=1:30:00", Holiday)]
    [DataRow("d:=1:30:01", "")]
    [DataRow("d:<30m", Episode2)]
    [DataRow("d:<1s", "")]
    [DataRow("d:3h", "")]
    [DataRow("e:mkv d:>0", Episode2)]
    [DataRow("episode, d:>1h", Episode10 + "|" + Episode2 + "|" + Holiday)]
    [DataRow("holiday d:long", Holiday)]
    [DataRow("*media -d:>1h", Photo + "|" + Episode2 + "|" + Episode10)]
    [DataRow("*media -d:>0", Photo + "|" + Episode10)]
    [DataRow("*media -d:25 e:mkv", Episode10)]
    public Task FiltersByDuration(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("r:hr", Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow("r:HR e:mkv", Episode2)]
    [DataRow("r:lr", "")]
    [DataRow("*media -r:hr", Episode10)]
    [DataRow("r:hr, r:lr", Photo + "|" + Holiday + "|" + Episode2)]
    public Task FiltersByHighOrLowResolution(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task HighResolutionFollowsTheThresholdOfEachKind()
    {
        // The thresholds of the HR/LR marks, marks off: a 1280×720 video and a 4032×3024 photo become LR.
        await using var services = await CoreServices.CreateAsync(_library, s =>
        {
            s["Sfe:Browse:VideoHighResolutionPixels"] = "1000";
            s["Sfe:Browse:ImageHighResolutionPixels"] = "3500";
        });
        async Task<string[]> FindAsync(string query) =>
            (
                await services
                    .Get<FileSearchService>()
                    .SearchAsync(new SearchAsk { Query = query, Limit = 100 }, TestContext.CancellationToken)
            )!
                .Items.Select(i => i.Path)
                .ToArray();

        CollectionAssert.AreEquivalent(new[] { Holiday }, await FindAsync("r:hr"));
        CollectionAssert.AreEquivalent(new[] { Photo, Episode2 }, await FindAsync("r:lr"));
        CollectionAssert.AreEquivalent(new[] { Photo, Episode2, Episode10 }, await FindAsync("*media -r:hr"));
    }

    [TestMethod]
    public async Task ResultsCarryTheDurationOfVideos()
    {
        var items = (
            await _services
                .Get<FileSearchService>()
                .SearchAsync(new SearchAsk { Query = "*media", Limit = 100 }, TestContext.CancellationToken)
        )!.Items;

        Assert.AreEqual(5400.4, items.Single(i => i.Path == Holiday).Duration);
        Assert.AreEqual(1500, items.Single(i => i.Path == Episode2).Duration);
        Assert.IsNull(items.Single(i => i.Path == Episode10).Duration, "Unreadable: not listed as 0.");
        Assert.IsNull(items.Single(i => i.Path == Photo).Duration);
    }

    [TestMethod]
    [DataRow("*media -e:mkv", Holiday + "|" + Photo)]
    [DataRow("*media -e:mkv -e:jpg", Holiday)]
    [DataRow("*media -E:.MKV, e:jpg", Holiday + "|" + Photo)]
    [DataRow("episode -e:mkv", "")]
    [DataRow("*media -s:>1mb", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("*media -s:5mb", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("*media -s:<1mb -s:>4mb", "")]
    [DataRow("*media -w:>=1920", Episode10 + "|" + Episode2)]
    [DataRow("*media -h:720", Photo + "|" + Holiday + "|" + Episode10)]
    [DataRow("*media -r:1920x1080", Photo + "|" + Episode2 + "|" + Episode10)]
    [DataRow("*media -r:>1000x1000", Episode2 + "|" + Episode10)]
    [DataRow("*media -r:>2000x1000", Episode2 + "|" + Episode10 + "|" + Holiday)]
    [DataRow("*media -w:1920 w:>0", Photo + "|" + Episode2)]
    [DataRow("rfile -w:1920", RFile1)]
    [DataRow("photo -s:big", Photo)]
    public Task NegatesSizeExtensionAndResolutionFilters(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task EveryTermAndItsNegationSplitTheVisibleFiles()
    {
        // The rule for "-": it finds exactly the files the term doesn't (unknown resolutions and durations included).
        var all = await SearchPathsAsync("s:>=0b");
        string[] terms =
        [
            "episode",
            "e:mkv",
            "e:txt",
            "s:<1mb",
            "s:5mb",
            "s:=10b",
            "w:>=1920",
            "w:<2000",
            "h:720",
            "r:1920x1080",
            "r:<=1920x1080",
            "r:hr",
            "r:lr",
            "d:>1h",
            "d:25m",
            "d:<=1:30:00",
            "type:image",
            "type:video",
            "type:audio",
            "type:other",
            "t:animal",
            "t:vac",
            "special:untagged",
            "fav:yes",
            "fav:no",
            "rating:4",
            "rating:>=4",
            "rating:<3",
            "rating:none",
            "health:temp",
            "health:badext",
            "health:broken",
            "health:name",
            "taken:2024",
            "taken:<2024",
            "taken:>=2024-07-14",
            "taken:2024-07-01..2024-07-30",
            "camera:fuji",
            "camera:\"apple iphone\"",
            "iso:>3200",
            "iso:<=6400",
            "gps:yes",
            "gps:no",
            "artist:nina",
            "artist:\"miles davis\"",
            "album:blue",
            "genre:jazz",
            "year:1959",
            "year:<1960",
            "year:1970..1989",
            "year:>=1980",
            "desc:beach",
            "desc:\"by the sea\"",
            "desc:yes",
            "desc:no",
        ];
        foreach (var term in terms)
        {
            var found = await SearchPathsAsync(term);
            var negated = await SearchPathsAsync("-" + term);
            CollectionAssert.AreEquivalent(all, found.Concat(negated).ToArray(), $"“{term}” and “-{term}”");
            Assert.IsFalse(found.Intersect(negated).Any(), $"“{term}” and “-{term}” overlap");
        }
    }

    [TestMethod]
    public async Task SizeFiltersCountEveryMatchingFile()
    {
        // 16 files of 10 bytes; RFile2 (2 KB) is the only other one under 1 MB besides the media, and it is hidden.
        Assert.HasCount(16, await SearchPathsAsync("s:<1kb"));
        Assert.HasCount(16, await SearchPathsAsync("s:=10b"));
        Assert.HasCount(16, await SearchPathsAsync("s:<=10b"));
        Assert.HasCount(19, await SearchPathsAsync("s:<1mb"));
        Assert.HasCount(20, await SearchPathsAsync("s:>=0b"));
    }
}
