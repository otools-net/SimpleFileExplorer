using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Each account's favourites and ratings (agents/docs/features/favourites-and-ratings.md): the routes, listings and
/// searches showing them, renames and deletes, rights and the update that brings them.
/// </summary>
[TestClass]
public sealed class FileMarkTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/marks";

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
    public async Task AFileIsMarkedRatedAndUnmarked()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var favourite = await MarkAsync(admin, new FileMarkInput("RFile1.txt", Favourite: true));
        var rated = await MarkAsync(admin, new FileMarkInput("RFile1.txt", Rating: 4));
        var unfavoured = await MarkAsync(admin, new FileMarkInput("RFile1.txt", Favourite: false));
        var cleared = await MarkAsync(admin, new FileMarkInput("RFile1.txt", Rating: 0));

        Assert.AreEqual(new FileMarkView("RFile1.txt", true, null), favourite);
        Assert.AreEqual(new FileMarkView("RFile1.txt", true, 4), rated, "The favourite stays when rated");
        Assert.AreEqual(new FileMarkView("RFile1.txt", false, 4), unfavoured, "The rating stays");
        Assert.AreEqual(new FileMarkView("RFile1.txt", false, null), cleared);
    }

    [TestMethod]
    public async Task OnlyFilesOfTheLibraryAndWholeRatingsAreTaken()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var missing = await PutAsync(admin, Url, new FileMarkInput("Nowhere.txt", Favourite: true));
        using var folder = await PutAsync(admin, Url, new FileMarkInput("Media", Favourite: true));
        using var tooMany = await PutAsync(admin, Url, new FileMarkInput("RFile1.txt", Rating: 6));
        using var nothing = await PutAsync(admin, Url, new FileMarkInput("RFile1.txt"));
        using var unknownInBatch = await PutAsync(
            admin,
            $"{Url}/batch",
            new FileMarksInput(["RFile1.txt", "Nowhere.txt"], Favourite: true)
        );
        var tooLong = Enumerable.Repeat("RFile1.txt", FileMarkService.MaxFilesPerChange + 1).ToList();
        using var overLimit = await PutAsync(admin, $"{Url}/batch", new FileMarksInput(tooLong, Favourite: true));

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownInBatch.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, overLimit.StatusCode);
        var listed = await GetAsync<DirectoryListing>(admin, $"{V1}/browse");
        Assert.IsNull(listed.Items.Single(i => i.Name == "RFile1.txt").Favourite, "A refused batch changes nothing");
    }

    [TestMethod]
    public async Task ListingsAndSearchesShowTheAccountsOwnMarks()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await MarkManyAsync(admin, new FileMarksInput(["Media/photo.jpg", "RFile1.txt"], Favourite: true));
        await MarkAsync(admin, new FileMarkInput("Media/photo.jpg", Rating: 5));
        await MarkAsync(alice, new FileMarkInput("Media/Episode 2.mkv", Rating: 3));

        var adminMedia = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var aliceMedia = await GetAsync<DirectoryListing>(alice, $"{V1}/browse?path=Media");
        var adminFavourites = await GetAsync<SearchResults>(admin, $"{V1}/search?q=fav:yes");
        var aliceFavourites = await GetAsync<SearchResults>(alice, $"{V1}/search?q=fav:yes");
        var aliceRated = await GetAsync<SearchResults>(alice, $"{V1}/search?q=rating:>=3");

        var photo = adminMedia.Items.Single(i => i.Name == "photo.jpg");
        Assert.IsTrue(photo.Favourite);
        Assert.AreEqual(5, photo.Rating);
        Assert.IsNull(aliceMedia.Items.Single(i => i.Name == "photo.jpg").Favourite, "Alice has her own");
        Assert.AreEqual(3, aliceMedia.Items.Single(i => i.Name == "Episode 2.mkv").Rating);
        CollectionAssert.AreEquivalent(
            new[] { "Media/photo.jpg", "RFile1.txt" },
            adminFavourites.Items.Select(i => i.Path).ToArray()
        );
        Assert.IsTrue(adminFavourites.Items.All(i => i.Favourite == true), "Search results carry the marks too");
        Assert.IsEmpty(aliceFavourites.Items);
        Assert.AreEqual("Media/Episode 2.mkv", aliceRated.Items.Single().Path);
    }

    [TestMethod]
    public async Task MarksFollowARenamedFileAndGoWithADeletedOne()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await MarkManyAsync(admin, new FileMarksInput(["RFile1.txt", "ChildDir/AFile1.txt"], Favourite: true));

        using (var renamed = await PostAsync(admin, $"{V1}/files/rename", new RenameRequest("RFile1.txt", "Kept.txt")))
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        using (var deleted = await PostAsync(admin, $"{V1}/files/delete", new DeleteRequest(["ChildDir/AFile1.txt"])))
            Assert.AreEqual(HttpStatusCode.OK, deleted.StatusCode, await deleted.Content.ReadAsStringAsync(Token));
        _library.AddFile("ChildDir/AFile1.txt", 10);

        var favourites = await GetAsync<SearchResults>(admin, $"{V1}/search?q=fav:yes");
        var child = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=ChildDir");

        Assert.AreEqual("Kept.txt", favourites.Items.Single().Path);
        Assert.IsNull(child.Items.Single(i => i.Name == "AFile1.txt").Favourite, "A new file of the same name");
    }

    [TestMethod]
    public async Task TaggingEveryMatchOfAFavouritesSearchTagsTheAccountsFavourites()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await MarkManyAsync(admin, new FileMarksInput(["Media/photo.jpg", "RFile1.txt"], Favourite: true));
        using var created = await PostAsync(admin, $"{V1}/tags", new TagInput("Best"));
        var tag = (await created.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!;

        var scope = await GetAsync<ScopeTags>(admin, $"{V1}/file-tags/scope?q=fav:yes");
        using var changed = await PostAsync(
            admin,
            $"{V1}/file-tags/scope",
            new ScopeTagChange("", Query: "fav:yes", Add: [tag.Id])
        );
        var result = (await changed.Content.ReadFromJsonAsync<ScopeTagChangeResult>(Json, Token))!;

        Assert.AreEqual(2, scope.Files);
        Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode);
        Assert.AreEqual(2, result.Added);
    }

    [TestMethod]
    public async Task VisitorsWithoutAnAccountMarkNothingAndFindNoFavourites()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await MarkAsync(admin, new FileMarkInput("RFile1.txt", Favourite: true));
        using (var open = await PutAsync(admin, $"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);

        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        using var put = await PutAsync(visitor, Url, new FileMarkInput("RFile1.txt", Favourite: true));
        var favourites = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=fav:yes");
        var unrated = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=rating:none RFile1");

        Assert.IsFalse(RightCatalog.Find(Rights.Marks)!.GuestAllowed);
        Assert.IsTrue(
            put.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            put.StatusCode.ToString()
        );
        Assert.IsEmpty(favourites.Items, "Nobody's marks: no favourites");
        Assert.AreEqual("RFile1.txt", unrated.Items.Single().Path, "Nobody's marks: nothing rated");
    }

    /// <summary>
    /// An install before 2.1 has no FileMarks table and its built-in groups lack the right: the update adds the table
    /// to the SQLite file and gives the right to the Administrators and Users groups.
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
                DROP TABLE "FileMarks";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.Marks}';
                UPDATE "Tenants" SET "RightsRevision" = 19;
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
        var marked = await MarkAsync(admin, new FileMarkInput("RFile1.txt", Rating: 2));

        Assert.AreEqual(2, marked.Rating);
        Assert.Contains(Rights.Marks, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.Marks, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.Marks, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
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

    private async Task<FileMarkView> MarkAsync(HttpClient client, FileMarkInput input)
    {
        using var response = await PutAsync(client, Url, input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FileMarkView>(Json, Token))!;
    }

    private async Task<List<FileMarkView>> MarkManyAsync(HttpClient client, FileMarksInput input)
    {
        using var response = await PutAsync(client, $"{Url}/batch", input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<FileMarkView>>(Json, Token))!;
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
