using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// Search terms on their own, negated and combined: name, full path (<c>*</c>), exclusion, size, extension, tags (by
/// name, shorthand, alias, through parents, negated, untagged) and alternatives, run against an indexed, tagged
/// <see cref="TestLibrary"/>.
/// </summary>
/// <remarks>
/// Tags of the fixture (<see cref="TagLibraryAsync"/>):
/// <code>
/// Animal ─┬─ Cat ── Kitten (alias "Kitty")
///         └─ Dog
/// Vacation (shorthand "Vac", alias "Holiday trip")
/// Science Fiction
///
/// Media/photo.jpg                  Cat, Vacation
/// Media/Holiday 2020.mp4           Dog, Vacation
/// Media/Episode 2.mkv              Kitten, Science Fiction
/// Media/Episode 10.mkv             Science Fiction
/// RFile1.txt                       Dog
/// RFile2                           Archived (hidden: left out unless the search asks for it)
/// ChildDir/AFile1.txt              Favorite
/// RepeatedDir/ChildDir/AFile1.txt  Cat
/// </code> Sizes: Holiday 2020.mp4 5 MB, Episode 10.mkv 300 KB, Episode 2.mkv 200 KB, photo.jpg 3 KB, RFile2 2 KB,
/// every other file 10 bytes. File names are indexed without their extension. Resolutions
/// (<see cref="SetResolutionsAsync"/>): photo.jpg 4032×3024, Holiday 2020.mp4 1920×1080, Episode 2.mkv 1280×720,
/// Episode 10.mkv unreadable (0×0), every other file unknown; all HR by the default thresholds (photos 1500, videos
/// 720). Durations: Holiday 2020.mp4 1:30:00.4, Episode 2.mkv 25:00, Episode 10.mkv unreadable (0), others unknown.
/// Favourites of the searching account and the files' ratings: <see cref="MarkLibraryAsync"/>. Photo details:
/// <see cref="SetPhotoDetailsAsync"/>. Music tags: <see cref="SetMusicTagsAsync"/>.
/// </remarks>
[TestClass]
public sealed partial class SearchCombinationTests
{
    private const string Photo = "Media/photo.jpg";
    private const string Holiday = "Media/Holiday 2020.mp4";
    private const string Episode2 = "Media/Episode 2.mkv";
    private const string Episode10 = "Media/Episode 10.mkv";
    private const string RFile1 = "RFile1.txt";
    private const string RFile2 = "RFile2";
    private const string ChildAFile1 = "ChildDir/AFile1.txt";
    private const string ChildAFile2 = "ChildDir/AFile2";
    private const string RepeatedAFile1 = "RepeatedDir/ChildDir/AFile1.txt";
    private const string RepeatedAFile2 = "RepeatedDir/ChildDir/AFile2";
    private const string Special = "SpecialDir/" + TestLibrary.SpecialFolder;
    private const string Done = "100%_done[1].txt";
    private const string RDFile1 = "RepeatedDir/RDFile1.txt";
    private const string RDFile2 = "RepeatedDir/RDFile2.txt";
    private const string RepeatedRDFile1 = "RepeatedDir/RepeatedDir/RDFile1.txt";
    private const string RepeatedRDFile2 = "RepeatedDir/RepeatedDir/RDFile2.txt";
    private const string SDEnglish = "SpecialDir/SDEnglish.con";
    private const string SDSpanish = "SpecialDir/SDEspañol";
    private const string SDRussian = "SpecialDir/SDРусский.txt";
    private const string SFEnglish = Special + "/SFEnglish.con";
    private const string SFSpanish = Special + "/SFEspañol";
    private const string SFRussian = Special + "/SFРусский.txt";

    /// <summary>
    /// The ten .txt files, all 10 bytes and untagged but for RFile1 (Dog), ChildDir/AFile1 (Favorite),
    /// RepeatedDir/ChildDir/AFile1 (Cat).
    /// </summary>
    private const string TextFiles =
        RFile1
        + "|"
        + Done
        + "|"
        + ChildAFile1
        + "|"
        + RDFile1
        + "|"
        + RDFile2
        + "|"
        + RepeatedAFile1
        + "|"
        + RepeatedRDFile1
        + "|"
        + RepeatedRDFile2
        + "|"
        + SDRussian
        + "|"
        + SFRussian;

    /// <summary>The visible files without an extension (RFile2 has none too, but is hidden).</summary>
    private const string NoExtension = ChildAFile2 + "|" + RepeatedAFile2 + "|" + SDSpanish + "|" + SFSpanish;

    private const string MediaFiles = Photo + "|" + Holiday + "|" + Episode2 + "|" + Episode10;

    /// <summary>The 20 files a search can find without naming a hidden tag.</summary>
    private const string Visible = TextFiles + "|" + NoExtension + "|" + MediaFiles + "|" + SDEnglish + "|" + SFEnglish;

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        var log = new WarningLog();
        _services = await CoreServices.CreateAsync(_library, logging: log.AddTo);
        var progress = new ScanProgress();
        await _services
            .Get<DirectoryIndexer>()
            .IndexAsync(_library.Root, true, progress, TestContext.CancellationToken);
        Assert.AreEqual(0, progress.Errors, log.ToString());
        await TagLibraryAsync();
        await SetResolutionsAsync();
        await MarkLibraryAsync();
        await SetPhotoDetailsAsync();
        await SetMusicTagsAsync();
        await DescribeLibraryAsync();
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    private async Task AssertFindsAsync(string query, string expected, string path = "")
    {
        var paths = await SearchPathsAsync(query, path);
        CollectionAssert.AreEquivalent(
            expected.Split('|', StringSplitOptions.RemoveEmptyEntries),
            paths,
            $"“{query}” found: {string.Join(", ", paths)}"
        );
    }

    private async Task<string[]> SearchPathsAsync(string query, string path = "") => (
            (
                await _services
                    .Get<FileSearchService>()
                    .SearchAsync(
                        new SearchAsk
                        {
                            Query = query,
                            Folder = path,
                            Limit = 100,
                            Account = Account,
                        },
                        TestContext.CancellationToken
                    )
            ) ?? throw new AssertFailedException("Search scope not found.")
        ).Items.Select(i => i.Path).ToArray();

    /// <summary>
    /// The fixture's media are not real pictures: their resolutions and durations are written into the index.
    /// </summary>
    private async Task SetResolutionsAsync()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        foreach (
            var (path, width, height, duration) in new (string, int, int, double?)[]
            {
                (Photo, 4032, 3024, null),
                (Holiday, 1920, 1080, 5400.4),
                (Episode2, 1280, 720, 1500),
                (Episode10, 0, 0, 0),
            }
        )
        {
            var fullName = _library.FullPath(path);
            Assert.AreEqual(
                1,
                await db
                    .Files.Where(f => f.FullName == fullName)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(f => f.Width, width)
                                .SetProperty(f => f.Height, height)
                                .SetProperty(f => f.Duration, duration),
                        TestContext.CancellationToken
                    )
            );
        }
    }

    private async Task TagLibraryAsync()
    {
        var tags = _services.Get<TagService>();
        async Task<int> CreateAsync(TagInput input)
        {
            var result = await tags.CreateAsync(input, TestContext.CancellationToken);
            Assert.AreEqual(TagEditStatus.Ok, result.Status);
            return result.Tag!.Id;
        }

        async Task TagAsync(string[] paths, params int[] tagIds)
        {
            var (result, errors) = await tags.ChangeFileTagsAsync(
                new FileTagChange(paths, Add: tagIds),
                TestContext.CancellationToken
            );
            Assert.IsNotNull(result, string.Join("; ", errors?.SelectMany(e => e.Value) ?? []));
        }

        var animal = await CreateAsync(new TagInput("Animal"));
        var cat = await CreateAsync(new TagInput("Cat", ParentIds: [animal]));
        var kitten = await CreateAsync(new TagInput("Kitten", Aliases: ["Kitty"], ParentIds: [cat]));
        var dog = await CreateAsync(new TagInput("Dog", ParentIds: [animal]));
        var vacation = await CreateAsync(new TagInput("Vacation", Shorthand: "Vac", Aliases: ["Holiday trip"]));
        var scienceFiction = await CreateAsync(new TagInput("Science Fiction"));

        await TagAsync([Photo, RepeatedAFile1], cat);
        await TagAsync([Photo, Holiday], vacation);
        await TagAsync([Holiday, RFile1], dog);
        await TagAsync([Episode2], kitten);
        await TagAsync([Episode2, Episode10], scienceFiction);
        await TagAsync([RFile2], BuiltInTags.Archived);
        await TagAsync([ChildAFile1], BuiltInTags.Favorite);
    }
}
