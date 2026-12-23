using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// How far each account played the library's files (agents/docs/features/watched-and-resume.md): the routes and their
/// throttle, listings and searches showing it, renames and deletes, rights, and the update that brings it.
/// </summary>
[TestClass]
public sealed class PlaybackTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/playback";
    private const string Episode = "Media/Episode 2.mkv";

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AReportIsKeptAndListingsAndSearchesShowIt()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var reported = await ReportAsync(admin, new PlaybackInput(Episode, 60, 1200));
        var media = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var watched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:yes");
        var notWatched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:no Episode");

        Assert.AreEqual(new PlaybackView(Episode, 60, 1200, false), reported);
        Assert.AreEqual(new PlaybackSummary(60, 1200, false), media.Items.Single(i => i.Path == Episode).Playback);
        Assert.IsNull(media.Items.Single(i => i.Name == "photo.jpg").Playback, "Never played");
        Assert.IsEmpty(watched.Items, "Not to the end yet");
        Assert.Contains(Episode, notWatched.Items.Select(i => i.Path).ToList());
        Assert.AreEqual(60, notWatched.Items.Single(i => i.Path == Episode).Playback!.Position, "Searches carry it");
    }

    [TestMethod]
    public async Task ReportsTooCloseTogetherAreNotWrittenUnlessTheyFinishTheFile()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await ReportAsync(admin, new PlaybackInput(Episode, 60, 1200));

        var tooSoon = await ReportAsync(admin, new PlaybackInput(Episode, 75, 1200));
        var ended = await ReportAsync(admin, new PlaybackInput(Episode, 1200, 1200, Ended: true));
        var replayed = await ReportAsync(admin, new PlaybackInput(Episode, 10, 1200));

        Assert.AreEqual(60, tooSoon.Position, "Throttled: the last position written stays");
        Assert.IsTrue(ended.Finished, "Finishing is always written");
        Assert.IsTrue(replayed.Finished, "A watched file stays watched");
    }

    [TestMethod]
    public async Task AFileStoppedNearItsEndCountsAsWatched()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var credits = await ReportAsync(admin, new PlaybackInput(Episode, 1150, 1200));
        var watched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:yes");
        var clip = await ReportAsync(admin, new PlaybackInput("Media/Episode 10.mkv", 2, 20));

        Assert.IsTrue(credits.Finished, "Within the last 5 % of a film");
        Assert.AreEqual(Episode, watched.Items.Single().Path);
        Assert.IsFalse(clip.Finished, "A short clip isn't watched at its start");
    }

    [TestMethod]
    public async Task FilesAreMarkedAsWatchedAndUnwatched()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await ReportAsync(admin, new PlaybackInput(Episode, 60, 1200));
        string[] both = [Episode, "Media/Holiday 2020.mp4"];

        var marked = await SetWatchedAsync(admin, new WatchedInput(both, true));
        var watched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:yes");
        var others = await GetAsync<SearchResults>(admin, $"{V1}/search?q=-watched:yes path:Media");
        var unmarked = await SetWatchedAsync(admin, new WatchedInput(both, false));
        var media = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");

        Assert.IsTrue(marked.All(v => v is { Finished: true, Position: 0 }), "Watched: nothing to go on from");
        CollectionAssert.AreEquivalent(both, watched.Items.Select(i => i.Path).ToArray());
        Assert.IsFalse(others.Items.Any(i => both.Contains(i.Path)), "Negated");
        Assert.IsTrue(unmarked.All(v => v is { Finished: false, Position: 0 }));
        Assert.IsTrue(media.Items.All(i => i.Playback is null), "Unwatched: forgotten");
    }

    [TestMethod]
    public async Task OnlyFilesOfTheLibraryAndValidPositionsAreTaken()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var missing = await PutAsync(admin, Url, new PlaybackInput("Nowhere.mkv", 1));
        using var folder = await PutAsync(admin, Url, new PlaybackInput("Media", 1));
        using var negative = await PutAsync(admin, Url, new PlaybackInput(Episode, -1));
        using var noPosition = await PutAsync(admin, Url, new PlaybackInput(Episode, null));
        using var badLength = await PutAsync(admin, Url, new PlaybackInput(Episode, 1, 0));
        using var unknownInBatch = await PutAsync(admin, $"{Url}/batch", new WatchedInput([Episode, "Nowhere"], true));
        using var noChoice = await PutAsync(admin, $"{Url}/batch", new WatchedInput([Episode]));

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noPosition.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, badLength.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownInBatch.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noChoice.StatusCode);
    }

    [TestMethod]
    public async Task EachAccountHasItsOwn()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await SetWatchedAsync(admin, new WatchedInput([Episode], true));

        var adminMedia = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var aliceMedia = await GetAsync<DirectoryListing>(alice, $"{V1}/browse?path=Media");
        var aliceWatched = await GetAsync<SearchResults>(alice, $"{V1}/search?q=watched:yes");

        Assert.IsTrue(adminMedia.Items.Single(i => i.Path == Episode).Playback!.Finished);
        Assert.IsNull(aliceMedia.Items.Single(i => i.Path == Episode).Playback, "Alice has her own");
        Assert.IsEmpty(aliceWatched.Items);
    }

    [TestMethod]
    public async Task PlaybackFollowsARenamedFileAndGoesWithADeletedOne()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await ReportAsync(admin, new PlaybackInput(Episode, 60, 1200));
        await SetWatchedAsync(admin, new WatchedInput(["Media/Holiday 2020.mp4"], true));

        using (var renamed = await PostAsync(admin, $"{V1}/files/rename", new RenameRequest(Episode, "Kept.mkv")))
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        using (
            var deleted = await PostAsync(admin, $"{V1}/files/delete", new DeleteRequest(["Media/Holiday 2020.mp4"]))
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, deleted.StatusCode, await deleted.Content.ReadAsStringAsync(Token));
        }

        _library.AddFile("Media/Holiday 2020.mp4", 10);

        var media = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var watched = await GetAsync<SearchResults>(admin, $"{V1}/search?q=watched:yes");

        Assert.AreEqual(60, media.Items.Single(i => i.Name == "Kept.mkv").Playback!.Position);
        Assert.IsNull(media.Items.Single(i => i.Name == "Holiday 2020.mp4").Playback, "A new file of the same name");
        Assert.IsEmpty(watched.Items);
    }

    [TestMethod]
    public async Task VisitorsAndAccountsWithoutTheRightKeepNothing()
    {
        var factory = Factory(settings => settings["Sfe:Rights:Disabled:0"] = Rights.Playback);
        var admin = await ApiClients.SetUpAsync(factory, Token);
        using (var open = await PutAsync(admin, $"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        // Searches read the index: a favourite indexes the folder.
        using (var favourite = await PutAsync(admin, $"{V1}/me/favourites", new FavouriteInput(Episode, true)))
            Assert.AreEqual(HttpStatusCode.OK, favourite.StatusCode);

        using var byAdmin = await PutAsync(admin, Url, new PlaybackInput(Episode, 60));
        using var byVisitor = await PutAsync(visitor, Url, new PlaybackInput(Episode, 60));
        var watched = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=watched:no Episode");

        Assert.IsFalse(RightCatalog.Find(Rights.Playback)!.GuestAllowed);
        Assert.AreEqual(HttpStatusCode.Forbidden, byAdmin.StatusCode, "Turned off for the server");
        Assert.IsTrue(
            byVisitor.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            byVisitor.StatusCode.ToString()
        );
        Assert.AreEqual(Episode, watched.Items.Single().Path, "Nobody's: nothing is watched");
    }

    [TestMethod]
    public async Task ADeletedAccountsPlaybackLeavesTheIndex()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await ReportAsync(alice, new PlaybackInput(Episode, 60, 1200));
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var aliceId = (await accounts.GetUsersAsync(null, Token)).Single(u => u.UserName == "alice").Id;
        var cleanup = (await LibraryAsync(factory)).Services.GetRequiredService<FavouriteCleanup>();
        CollectionAssert.Contains((await cleanup.AccountsAsync(Token)).ToList(), aliceId);

        using (var deleted = await admin.DeleteAsync($"{V1}/access/users/{aliceId}", Token))
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);

        var limit = DateTime.UtcNow + SlowWork.Limit(10);
        while ((await cleanup.AccountsAsync(Token)).Contains(aliceId))
        {
            if (DateTime.UtcNow > limit)
                Assert.Fail("Alice's playback is still there");
            await Task.Delay(50, Token);
        }
    }

    /// <summary>
    /// An install before 2.1 has no playback table, and its built-in groups lack the right: the update adds the table
    /// and its index to the SQLite file, and gives the right to the Administrators and Users groups.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTableAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "PlaybackStates";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.Playback}';
                UPDATE "Tenants" SET "RightsRevision" = 22;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var reported = await ReportAsync(admin, new PlaybackInput(Episode, 60, 1200));

        Assert.AreEqual(60, reported.Position);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE name = 'IX_PlaybackStates_UserId_UpdatedAt'";
            Assert.AreEqual(1L, await command.ExecuteScalarAsync(Token), "The index of an account's rows");
        }
        Assert.Contains(Rights.Playback, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.Playback, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.Playback, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }

    private async Task<TenantHost> LibraryAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        return (await factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token))!;
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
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
        using var response = await PutAsync(client, Url, input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<PlaybackView>(Json, Token))!;
    }

    private async Task<List<PlaybackView>> SetWatchedAsync(HttpClient client, WatchedInput input)
    {
        using var response = await PutAsync(client, $"{Url}/batch", input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<PlaybackView>>(Json, Token))!;
    }

    private Task<HttpResponseMessage> PutAsync<T>(HttpClient client, string url, T input) =>
        client.PutAsJsonAsync(url, input, Json, Token);

    private Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string url, T input) =>
        client.PostAsJsonAsync(url, input, Json, Token);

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
