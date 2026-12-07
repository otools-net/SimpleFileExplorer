using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Search.Facets;
using Otools.Net.Sfe.Core.Search.Suggestions;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The search box's suggestions (<see cref="SearchSuggestionService"/>) and the filter panel's counts
/// (<see cref="SearchFacetService"/>) on an indexed library: each kind, the caps, folder rules, the folder searched,
/// the time limit and the threshold of the counts. Run on PostgreSQL too (<c>SFE_TEST_POSTGRES</c>): its prefixes are
/// ranges under the ICU collation.
/// </summary>
/// <remarks>
/// <code>
/// Music/Alpha/a1.mp3        artist Abba, tag Holiday
/// Music/Alpha/a2.mp3        artist ABBA
/// Music/Beta/b1.flac        artist Nina Simone
/// Music/Beta/b2.flac        artist AC/DC
/// Hidden/h1.mp3             artist Aerosmith (hidden by the folder rules of the tests that use them)
/// Photos/Holiday 2024/p1.jpg  taken 2024, tags Holiday, Home made
/// Photos/Home/p2.JPG          taken 2023, tag Home made
/// Photos/Hobbies/p3.jpeg
/// Caps/Cap01 … Caps/Cap12   one file each
/// </code> With <see cref="TestLibrary"/>'s files (Media/photo.jpg among them). Tags: Holiday, Home made, Vacation
/// (alias Hols), Hidden one (hidden), Cap01 … Cap12.
/// </remarks>
[TestClass]
public class SearchSuggestionTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        foreach (var file in Files)
            _library.AddFile(file, 10);
        for (var i = 1; i <= 12; i++)
            _library.AddFile($"Caps/Cap{i:00}/file.txt", 10);
        _services = await CreateServicesAsync(_library);
        var progress = new ScanProgress();
        await _services
            .Get<DirectoryIndexer>()
            .IndexAsync(_library.Root, true, progress, TestContext.CancellationToken);
        Assert.AreEqual(0, progress.Errors);
        await SetColumnsAsync();
        await TagAsync();
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (_services is not null)
        {
            await DropAsync(_services);
            await _services.DisposeAsync();
        }
        _library.Dispose();
    }

    /// <summary>The fixture's own files, not <see cref="TestLibrary"/>'s.</summary>
    private const string MusicAndPictures = "type:audio,type:image";

    private static readonly string[] Files =
    [
        "Music/Alpha/a1.mp3",
        "Music/Alpha/a2.mp3",
        "Music/Beta/b1.flac",
        "Music/Beta/b2.flac",
        "Hidden/h1.mp3",
        "Photos/Holiday 2024/p1.jpg",
        "Photos/Home/p2.JPG",
        "Photos/Hobbies/p3.jpeg",
    ];

    [TestMethod]
    public async Task AWordGetsTheTermsTagsAndFoldersStartingWithIt()
    {
        var found = await SuggestAsync("ho");

        CollectionAssert.AreEqual(
            new[] { "t:Holiday", "t:\"Home made\"", "t:Vacation" },
            Texts(found, SuggestionKind.Tag),
            "Vacation by its alias Hols"
        );
        CollectionAssert.AreEquivalent(
            new[] { "Photos/Hobbies", "Photos/Holiday 2024", "Photos/Home" },
            found.Where(s => s.Kind == SuggestionKind.Folder).Select(s => s.Path).ToArray()
        );
        Assert.IsEmpty(Texts(found, SuggestionKind.Term));
        CollectionAssert.AreEqual(new[] { "tag:", "taken:" }, Texts(await SuggestAsync("ta"), SuggestionKind.Term));
    }

    [TestMethod]
    public async Task ALeadingMinusIsKeptAndFindsNoFolder()
    {
        var found = await SuggestAsync("-ho");

        CollectionAssert.AreEqual(
            new[] { "-t:Holiday", "-t:\"Home made\"", "-t:Vacation" },
            Texts(found, SuggestionKind.Tag)
        );
        Assert.IsFalse(found.Any(s => s.Kind == SuggestionKind.Folder));
        CollectionAssert.AreEqual(new[] { "-tag:" }, Texts(await SuggestAsync("-tag"), SuggestionKind.Term));
    }

    [TestMethod]
    [DataRow("type:v", "type:video")]
    [DataRow("TYPE:", "TYPE:image|TYPE:video|TYPE:audio|TYPE:other")]
    [DataRow("fav:", "fav:yes|fav:no")]
    [DataRow("-gps:y", "-gps:yes")]
    [DataRow("rating:>", "rating:>=4|rating:>=3")]
    [DataRow("health:b", "health:broken|health:badext")]
    [DataRow("t:ho", "t:Holiday|t:\"Home made\"|t:Vacation")]
    [DataRow("tag:\"home m", "tag:\"Home made\"")]
    [DataRow("camera:can", "")]
    [DataRow("album:a", "")]
    [DataRow("s:>1", "")]
    public async Task ATermGetsItsValues(string word, string expected)
    {
        var found = await SuggestAsync(word);

        CollectionAssert.AreEqual(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), Texts(found, null));
    }

    [TestMethod]
    public async Task ArtistsAndExtensionsComeFromTheIndexOnceEach()
    {
        var artists = Texts(await SuggestAsync("artist:a"), SuggestionKind.Value);
        Assert.HasCount(3, artists, string.Join(", ", artists));
        Assert.IsTrue(artists[0] is "artist:Abba" or "artist:ABBA", artists[0]);
        CollectionAssert.AreEqual(new[] { "artist:AC/DC", "artist:Aerosmith" }, artists[1..]);

        CollectionAssert.AreEqual(
            new[] { "ARTIST:\"Nina Simone\"" },
            Texts(await SuggestAsync("ARTIST:nina"), SuggestionKind.Value),
            "the term as typed, the value as found"
        );
        CollectionAssert.AreEqual(
            new[] { "e:jpeg", "e:jpg" },
            Texts(await SuggestAsync("e:j"), SuggestionKind.Value),
            ".JPG and .jpg are one"
        );
    }

    [TestMethod]
    public async Task EachKindStopsAtItsCap()
    {
        var found = await SuggestAsync("cap");

        Assert.HasCount(SearchSuggestionService.MaxPerKind, Texts(found, SuggestionKind.Tag));
        Assert.HasCount(SearchSuggestionService.MaxPerKind, Texts(found, SuggestionKind.Folder));
        Assert.AreEqual("Cap01", found.First(s => s.Kind == SuggestionKind.Folder).Text);
    }

    [TestMethod]
    public async Task FolderRulesAndTheFolderSearchedKeepWhatTheAskerSees()
    {
        var visible = new PathFilter([new PathRegion("", ["Hidden", "Photos/Home"])]);

        var artists = Texts(await SuggestAsync("artist:ae", visible: visible), SuggestionKind.Value);
        var folders = await SuggestAsync("ho", visible: visible);
        var inMusic = await SuggestAsync("artist:", folder: "Music/Beta");
        var inPhotos = await SuggestAsync("ho", folder: "Photos/Holiday 2024");

        Assert.IsEmpty(artists);
        CollectionAssert.AreEquivalent(
            new[] { "Photos/Hobbies", "Photos/Holiday 2024" },
            folders.Where(s => s.Kind == SuggestionKind.Folder).Select(s => s.Path).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "artist:AC/DC", "artist:\"Nina Simone\"" },
            Texts(inMusic, SuggestionKind.Value)
        );
        Assert.IsFalse(inPhotos.Any(s => s.Kind == SuggestionKind.Folder), "the folder searched is not below itself");
    }

    [TestMethod]
    public async Task TagsOnlyForWhoMaySeeThem()
    {
        Assert.IsEmpty(Texts(await SuggestAsync("ho", tags: false), SuggestionKind.Tag));
        Assert.IsEmpty(await SuggestAsync("t:ho", tags: false));
    }

    [TestMethod]
    public async Task OutOfTimeGivesWhatWasFoundAndAnUnknownFolderNothing()
    {
        var service = new SearchSuggestionService(
            _services.Get<IDbContextFactory<SfeDbContext>>(),
            _services.Get<LibraryPaths>()
        )
        {
            Timeout = TimeSpan.Zero,
        };

        var found = await service.SuggestAsync(
            new SuggestAsk { Text = "ho", Tags = true },
            TestContext.CancellationToken
        );
        var elsewhere = await service.SuggestAsync(
            new SuggestAsk { Text = "ho", Folder = "../outside" },
            TestContext.CancellationToken
        );

        Assert.IsNotNull(found);
        Assert.IsFalse(found.Any(s => s.Kind != SuggestionKind.Term), "nothing read from the index in no time");
        Assert.IsNull(elsewhere);
        Assert.IsEmpty(await SuggestAsync("two words"));
        Assert.IsEmpty(await SuggestAsync(""));
    }

    [TestMethod]
    public async Task FacetsCountTheFilesOfTheSearchByValue()
    {
        var facets = await FacetsAsync(MusicAndPictures);

        Assert.AreEqual(8, facets.Total, "with Media/photo.jpg; Hobbies' picture has a hidden tag");
        Assert.IsFalse(facets.TooMany || facets.TimedOut);
        CollectionAssert.AreEqual(
            new[] { "type:image=3", "type:audio=5" },
            facets.Kinds.Select(c => $"{c.Term}={c.Count}").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "e:jpg=3", "e:mp3=3", "e:flac=2" },
            facets.Extensions.Select(c => $"{c.Term}={c.Count}").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "taken:2024=1", "taken:2023=1" },
            facets.Years.Select(c => $"{c.Term}={c.Count}").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "t:Holiday=2", "t:\"Home made\"=2" },
            facets.Tags.Select(c => $"{c.Term}={c.Count}").ToArray(),
            "the hidden tag is left out"
        );
    }

    [TestMethod]
    public async Task FacetsFollowFolderRulesAndStopAboveTheThresholdOrTheTime()
    {
        var visible = new PathFilter([new PathRegion("", ["Hidden", "Photos"])]);
        var hidden = await FacetsAsync(MusicAndPictures, visible: visible);
        var services = (
            _services.Get<IDbContextFactory<SfeDbContext>>(),
            _services.Get<LibraryPaths>(),
            _services.Get<FileSearchService>(),
            _services.Get<MediaClassifier>()
        );
        var small = new SearchFacetService(services.Item1, services.Item2, services.Item3, services.Item4)
        {
            MaxFiles = 3,
        };
        var slow = new SearchFacetService(services.Item1, services.Item2, services.Item3, services.Item4)
        {
            Timeout = TimeSpan.Zero,
        };

        var tooMany = await small.CountAsync(
            new SearchAsk { Query = MusicAndPictures, Limit = 1 },
            TestContext.CancellationToken
        );
        var late = await slow.CountAsync(
            new SearchAsk { Query = MusicAndPictures, Limit = 1 },
            TestContext.CancellationToken
        );

        Assert.AreEqual(5, hidden.Total, "the music seen and Media/photo.jpg");
        Assert.IsTrue(tooMany!.TooMany);
        Assert.AreEqual(4, tooMany.Total);
        Assert.IsEmpty(tooMany.Kinds);
        Assert.IsTrue(late!.TimedOut);
        Assert.IsEmpty(late.Kinds);
    }

    [TestMethod]
    [DataRow("Artist", "IX_Files_Artist")]
    [DataRow("Extension", "IX_Files_Extension")]
    public async Task APrefixIsSoughtOnTheColumnsIndexOnSqlite(string column, string index)
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        if (!db.Database.IsSqlite())
            Assert.Inconclusive("SQLite's plan only.");
        var query =
            column == "Artist"
                ? db
                    .Files.Where(PrefixPredicates.StartsWith<FileEntry>(db, f => f.Artist!, "ab"))
                    .Select(f => f.Artist!)
                : db
                    .Files.Where(PrefixPredicates.StartsWith<FileEntry>(db, f => f.Extension, ".j"))
                    .Select(f => f.Extension);

        var plan = await QueryPlanAsync(db, query.OrderBy(v => v).Take(1).ToQueryString());

        StringAssert.Contains(plan, $"USING COVERING INDEX {index} (", plan);
    }

    /// <summary>
    /// SQLite's plan of the query EF writes, its parameters bound as <c>ToQueryString</c> gives them.
    /// </summary>
    private async Task<string> QueryPlanAsync(SfeDbContext db, string sql)
    {
        var lines = sql.ReplaceLineEndings("\n").Split('\n');
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var command = connection.CreateCommand();
        foreach (var line in lines.Where(l => l.StartsWith(".param set ", StringComparison.Ordinal)))
        {
            var parts = line[".param set ".Length..].Split(' ', 2);
            var parameter = command.CreateParameter();
            parameter.ParameterName = parts[0];
            parameter.Value = parts[1].Trim().Trim('\'');
            command.Parameters.Add(parameter);
        }
        command.CommandText = "EXPLAIN QUERY PLAN " + string.Join('\n', lines.Where(l => !l.StartsWith('.')));
        await using var reader = await command.ExecuteReaderAsync(TestContext.CancellationToken);
        var plan = new List<string>();
        while (await reader.ReadAsync(TestContext.CancellationToken))
            plan.Add(reader.GetString(3));
        return string.Join(" | ", plan);
    }

    /// <summary>
    /// The services on the database of the tests (SQLite, or PostgreSQL with <c>SFE_TEST_POSTGRES</c>).
    /// </summary>
    protected virtual Task<CoreServices> CreateServicesAsync(TestLibrary library) => CoreServices.CreateAsync(library);

    /// <summary>Removes a database that outlives the test (a server's).</summary>
    protected virtual Task DropAsync(CoreServices services) => Task.CompletedTask;

    private static string[] Texts(IEnumerable<SearchSuggestion> found, SuggestionKind? kind) =>
        [.. found.Where(s => kind is null || s.Kind == kind).Select(s => s.Text)];

    private async Task<IReadOnlyList<SearchSuggestion>> SuggestAsync(
        string text,
        string? folder = null,
        PathFilter? visible = null,
        bool tags = true
    ) =>
        await _services
            .Get<SearchSuggestionService>()
            .SuggestAsync(
                new SuggestAsk
                {
                    Text = text,
                    Folder = folder,
                    Visible = visible,
                    Tags = tags,
                },
                TestContext.CancellationToken
            )
        ?? throw new AssertFailedException("Folder not found.");

    private async Task<SearchFacets> FacetsAsync(string query, PathFilter? visible = null) =>
        await _services
            .Get<SearchFacetService>()
            .CountAsync(
                new SearchAsk
                {
                    Query = query,
                    Limit = 1,
                    Visible = visible,
                },
                TestContext.CancellationToken
            )
        ?? throw new AssertFailedException("Folder not found.");

    private async Task SetColumnsAsync()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        foreach (
            var (path, artist) in new[]
            {
                ("Music/Alpha/a1.mp3", "Abba"),
                ("Music/Alpha/a2.mp3", "ABBA"),
                ("Music/Beta/b1.flac", "Nina Simone"),
                ("Music/Beta/b2.flac", "AC/DC"),
                ("Hidden/h1.mp3", "Aerosmith"),
            }
        )
        {
            var fullName = _library.FullPath(path);
            await db
                .Files.Where(f => f.FullName == fullName)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.Artist, artist), TestContext.CancellationToken);
        }
        foreach (var (path, year) in new[] { ("Photos/Holiday 2024/p1.jpg", 2024), ("Photos/Home/p2.JPG", 2023) })
        {
            var fullName = _library.FullPath(path);
            await db
                .Files.Where(f => f.FullName == fullName)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(f => f.TakenAt, new DateTime(year, 7, 14, 10, 30, 0)),
                    TestContext.CancellationToken
                );
        }
    }

    private async Task TagAsync()
    {
        var tags = _services.Get<TagService>();
        async Task<int> CreateAsync(TagInput input)
        {
            var result = await tags.CreateAsync(input, TestContext.CancellationToken);
            Assert.AreEqual(TagEditStatus.Ok, result.Status);
            return result.Tag!.Id;
        }

        async Task SetAsync(string[] paths, params int[] tagIds)
        {
            var (result, _) = await tags.ChangeFileTagsAsync(
                new FileTagChange(paths, Add: tagIds),
                TestContext.CancellationToken
            );
            Assert.IsNotNull(result);
        }

        var holiday = await CreateAsync(new TagInput("Holiday"));
        var homeMade = await CreateAsync(new TagInput("Home made"));
        await CreateAsync(new TagInput("Vacation", Aliases: ["Hols"]));
        var hidden = await CreateAsync(new TagInput("Hidden one", IsHidden: true));
        for (var i = 1; i <= 12; i++)
            await CreateAsync(new TagInput($"Cap{i:00}"));
        await SetAsync(["Music/Alpha/a1.mp3", "Photos/Holiday 2024/p1.jpg"], holiday);
        await SetAsync(["Photos/Holiday 2024/p1.jpg", "Photos/Home/p2.JPG"], homeMade);
        await SetAsync(["Photos/Hobbies/p3.jpeg"], hidden);
    }
}
