using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// How far each account read the library's PDFs and books, on the playback rows (agents/docs/features/
/// watched-and-resume.md), and the dashboard's Continue list of what it started and didn't finish.
/// </summary>
[TestClass]
public sealed class ReadingProgressTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/playback";
    private const string ContinueUrl = $"{V1}/me/playback/continue";
    private const string Episode = "Media/Episode 2.mkv";
    private const string Guide = "Books/Guide.pdf";
    private const string Manual = "Books/Manual.pdf";
    private const string Novel = "Books/Novel.epub";
    private const string Place = "epubcfi(/6/14!/4/2/10/1:356)";

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        foreach (var book in new[] { Guide, Manual, Novel })
            _library.AddFile(book, 10);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task APdfsPageAndABooksPlaceAreKeptAndListed()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var page = await ReportAsync(admin, new PlaybackInput(Guide, 96, 100));
        var lastPage = await ReportAsync(admin, new PlaybackInput(Manual, 12, 12));
        var book = await ReportAsync(admin, new PlaybackInput(Novel, 37.5, 100, Place: Place));
        var books = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Books");

        Assert.AreEqual(new PlaybackView(Guide, 96, 100, false), page, "A page near the end isn't the last");
        Assert.IsTrue(lastPage.Finished, "Read once the last page is reached");
        Assert.AreEqual(new PlaybackView(Novel, 37.5, 100, false, Place), book);
        Assert.AreEqual(
            new PlaybackSummary(37.5, 100, false, Place),
            books.Items.Single(i => i.Path == Novel).Playback,
            "Listings carry the place, to open the book there on another device"
        );
    }

    [TestMethod]
    public async Task ABookReadToItsEndIsReadAndMarkingItForgetsThePlace()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await ReportAsync(admin, new PlaybackInput(Novel, 40, 100, Place: Place));
        await ReportAsync(admin, new PlaybackInput(Guide, 3, 10));
        await ReportAsync(admin, new PlaybackInput(Manual, 2, 12));
        await ReportAsync(admin, new PlaybackInput(Episode, 1150, 1200, Place: Place));

        var ended = await ReportAsync(admin, new PlaybackInput(Novel, 99, 100, Ended: true, Place: Place));
        var read = await GetAsync<SearchResults>(admin, $"{V1}/search?q=read:yes");
        var watched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:yes");
        var unread = await GetAsync<SearchResults>(admin, $"{V1}/search?q=-read:yes e:pdf");
        var marked = await SetWatchedAsync(admin, new WatchedInput([Guide], true));
        var media = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");

        Assert.IsTrue(ended.Finished, "The end of its last section");
        CollectionAssert.AreEquivalent(new[] { Novel, Episode }, read.Items.Select(i => i.Path).ToArray());
        CollectionAssert.AreEquivalent(
            read.Items.Select(i => i.Path).ToArray(),
            watched.Items.Select(i => i.Path).ToArray(),
            "read: and watched: are the same term"
        );
        CollectionAssert.AreEquivalent(new[] { Guide, Manual }, unread.Items.Select(i => i.Path).ToArray());
        Assert.AreEqual(new PlaybackView(Guide, 0, 10, true), marked.Single());
        Assert.IsNull(media.Items.Single(i => i.Path == Episode).Playback!.Place, "Only books keep a place");
    }

    [TestMethod]
    public async Task AComicsPageIsKeptAsAPdfsAndItsLastPageReadsIt()
    {
        _library.AddFile("Books/Comic.cbz", 10);
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var page = await ReportAsync(admin, new PlaybackInput("Books/Comic.cbz", 23, 24));
        var last = await ReportAsync(admin, new PlaybackInput("Books/Comic.cbz", 24, 24));

        Assert.AreEqual(new PlaybackView("Books/Comic.cbz", 23, 24, false), page, "One page before the end");
        Assert.IsTrue(last.Finished, "Read once the last page is reached, not by the films' rule");
    }

    [TestMethod]
    public async Task APlaceTooLongIsRefused()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var place = new string('x', PlaybackState.MaxPlaceLength + 1);
        var input = new PlaybackInput(Novel, 1, 100, Place: place);

        using var response = await admin.PutAsJsonAsync(Url, input, Json, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task ContinueListsTheLatestUnfinishedFilesTheAccountSees()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        (string Path, double Position, double Length)[] started =
        [
            (Episode, 60, 1200),
            (Guide, 3, 10),
            (Novel, 20, 100),
        ];
        foreach (var (path, position, length) in started)
        {
            await ReportAsync(alice, new PlaybackInput(path, position, length));
            // Each a little later than the one before.
            await Task.Delay(20, Token);
        }
        await ReportAsync(alice, new PlaybackInput(Manual, 12, 12));
        await ReportAsync(admin, new PlaybackInput("Media/Episode 10.mkv", 60, 1200));

        var all = await GetAsync<ContinueListing>(alice, ContinueUrl);
        var two = await GetAsync<ContinueListing>(alice, $"{ContinueUrl}?limit=2");
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Id;
        var rule = new FolderRuleChange("Books", users, null, FolderLevel.Hidden);
        using (var hidden = await admin.PutAsJsonAsync($"{V1}/access/folder-rules", rule, Json, Token))
            Assert.AreEqual(HttpStatusCode.OK, hidden.StatusCode, await hidden.Content.ReadAsStringAsync(Token));
        var seen = await GetAsync<ContinueListing>(alice, ContinueUrl);

        CollectionAssert.AreEqual(
            new[] { Novel, Guide, Episode },
            all.Items.Select(i => i.Path).ToArray(),
            "Latest first; not the finished PDF, nor the administrator's video"
        );
        Assert.AreEqual(3, all.Items.Single(i => i.Path == Guide).Playback!.Position, "With the playback");
        CollectionAssert.AreEqual(new[] { Novel, Guide }, two.Items.Select(i => i.Path).ToArray());
        CollectionAssert.AreEqual(new[] { Episode }, seen.Items.Select(i => i.Path).ToArray(), "A folder hidden");
    }

    /// <summary>
    /// An install of the first 2.1 builds has the playback table without the place: the update adds the column.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsThePlaceColumn()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE "PlaybackStates" DROP COLUMN "Place";
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var admin = await ApiClients.SignInAsync(Factory(), ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        var book = await ReportAsync(admin, new PlaybackInput(Novel, 10, 100, Place: Place));

        Assert.AreEqual(Place, book.Place);
    }

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        return factory;
    }

    private async Task<HttpClient> AccountAsync(WebApplicationFactory<Program> factory, HttpClient admin, string name)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        var input = new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id]);
        using (var created = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token))
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        var client = await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    private async Task<PlaybackView> ReportAsync(HttpClient client, PlaybackInput input)
    {
        using var response = await client.PutAsJsonAsync(Url, input, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<PlaybackView>(Json, Token))!;
    }

    private async Task<List<PlaybackView>> SetWatchedAsync(HttpClient client, WatchedInput input)
    {
        using var response = await client.PutAsJsonAsync($"{Url}/batch", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<PlaybackView>>(Json, Token))!;
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
