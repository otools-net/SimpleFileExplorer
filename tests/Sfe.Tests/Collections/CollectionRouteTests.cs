using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api.Endpoints.Collections;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Collections;

/// <summary>
/// The routes of collections (agents/docs/features/collections.md): made, listed, paged in their order, changed by
/// their owner alone, seen by the space when shared, each reader seeing only the files they may see; the right, and
/// the update that brings the tables.
/// </summary>
[TestClass]
public sealed class CollectionRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/collections";
    private const string Photo = "Media/photo.jpg";
    private const string Episode = "Media/Episode 2.mkv";
    private const string Text = "RFile1.txt";
    private const string Other = "RFile2";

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
    public async Task ACollectionIsMadeWithFilesAndListsThemInItsOrder()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var made = await CreateAsync(admin, new CollectionCreateInput(" Holidays ", Paths: [Photo, Text, Episode]));
        var listed = await GetAsync<List<CollectionView>>(admin, Url);
        var first = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items?limit=2");
        var second = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items?limit=2&after={first.Next}");

        Assert.AreEqual("Holidays", made.Name, "Trimmed");
        Assert.AreEqual(3, made.Count);
        Assert.IsTrue(made.Mine);
        Assert.AreEqual(Photo, made.Cover, "No cover chosen: the first file");
        Assert.AreEqual(made.Id, listed.Single().Id);
        Assert.IsNull(listed.Single().Count, "No counts in the list");
        CollectionAssert.AreEqual(new[] { Photo, Text }, Paths(first));
        Assert.AreEqual(3, first.Total);
        CollectionAssert.AreEqual(new[] { Episode }, Paths(second));
        Assert.IsNull(second.Next);
        Assert.IsNull(second.Total, "Counted on the first page only");
    }

    [TestMethod]
    public async Task FilesAreAddedMovedAndTakenOut()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var made = await CreateAsync(admin, new CollectionCreateInput("Holidays", Paths: [Photo, Text]));

        var added = await PostOkAsync<CollectionView>(
            admin,
            $"{Url}/{made.Id}/items",
            new CollectionItemsInput([Other, Photo], Before: Text)
        );
        using (var moved = await PutAsync(admin, $"{Url}/{made.Id}/order", new CollectionItemsInput([Text, Photo])))
            Assert.AreEqual(HttpStatusCode.NoContent, moved.StatusCode);
        var order = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items");
        var removed = await PostOkAsync<CollectionView>(
            admin,
            $"{Url}/{made.Id}/items/remove",
            new CollectionRemoveInput([Photo, "Nowhere.txt"])
        );
        var after = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items");

        Assert.AreEqual(3, added.Count, "The photo was there already: it stays where it is");
        CollectionAssert.AreEqual(new[] { Other, Photo, Text }, Paths(order), "Moved to the end, in their order");
        Assert.AreEqual(2, removed.Count);
        CollectionAssert.AreEqual(new[] { Other, Text }, Paths(after));
    }

    [TestMethod]
    public async Task TheOwnerRenamesSharesChoosesACoverAndDeletes()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var made = await CreateAsync(admin, new CollectionCreateInput("Holidays", Paths: [Photo, Text]));

        var renamed = await PutOkAsync<CollectionView>(
            admin,
            $"{Url}/{made.Id}",
            new CollectionUpdateInput("Summer", true)
        );
        var covered = await PutOkAsync<CollectionView>(admin, $"{Url}/{made.Id}/cover", new CollectionCoverInput(Text));
        using var notAnItem = await PutAsync(admin, $"{Url}/{made.Id}/cover", new CollectionCoverInput(Other));
        using var badName = await PutAsync(admin, $"{Url}/{made.Id}", new CollectionUpdateInput("  "));
        using var deleted = await admin.DeleteAsync($"{Url}/{made.Id}", Token);
        using var gone = await admin.GetAsync($"{Url}/{made.Id}", Token);

        Assert.AreEqual(("Summer", true), (renamed.Name, renamed.Shared));
        Assert.AreEqual(Text, covered.Cover);
        Assert.IsTrue(covered.CoverChosen);
        Assert.AreEqual(HttpStatusCode.BadRequest, notAnItem.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, badName.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.IsTrue(File.Exists(_library.FullPath(Photo)), "The files stay");
    }

    [TestMethod]
    public async Task APrivateCollectionIsItsOwnersAndASharedOneIsReadBySpaceButChangedByItsOwnerOnly()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        var mine = await CreateAsync(admin, new CollectionCreateInput("Mine", Paths: [Text]));
        var ours = await CreateAsync(admin, new CollectionCreateInput("Ours", Shared: true, Paths: [Text]));

        var listed = await GetAsync<List<CollectionView>>(alice, Url);
        using var hidden = await alice.GetAsync($"{Url}/{mine.Id}/items", Token);
        var shared = await GetAsync<SearchResults>(alice, $"{Url}/{ours.Id}/items");
        using var rename = await PutAsync(alice, $"{Url}/{ours.Id}", new CollectionUpdateInput("Taken"));
        using var add = await PostAsync(alice, $"{Url}/{ours.Id}/items", new CollectionItemsInput([Other]));
        using var delete = await alice.DeleteAsync($"{Url}/{mine.Id}", Token);

        Assert.AreEqual("Ours", listed.Single().Name);
        Assert.IsFalse(listed.Single().Mine);
        Assert.AreEqual(ApiClients.AdminName, listed.Single().Owner);
        Assert.AreEqual(HttpStatusCode.NotFound, hidden.StatusCode, "Never said to exist");
        CollectionAssert.AreEqual(new[] { Text }, Paths(shared));
        Assert.AreEqual(HttpStatusCode.Forbidden, rename.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, add.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [TestMethod]
    public async Task EachReaderSeesAndCountsOnlyTheFilesTheyMaySee()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        var made = await CreateAsync(
            admin,
            new CollectionCreateInput("Ours", Shared: true, Paths: [Photo, Text, Episode])
        );
        await PutOkAsync<CollectionView>(admin, $"{Url}/{made.Id}/cover", new CollectionCoverInput(Photo));
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Id;
        var rule = new FolderRuleChange("Media", users, null, FolderLevel.Hidden);
        using (var ruled = await admin.PutAsJsonAsync($"{V1}/access/folder-rules", rule, Json, Token))
            Assert.AreEqual(HttpStatusCode.OK, ruled.StatusCode, await ruled.Content.ReadAsStringAsync(Token));

        var seen = await GetAsync<CollectionView>(alice, $"{Url}/{made.Id}");
        var listed = await GetAsync<List<CollectionView>>(alice, Url);
        var items = await GetAsync<SearchResults>(alice, $"{Url}/{made.Id}/items");
        var all = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items");

        Assert.AreEqual(1, seen.Count, "The hidden files are not counted");
        Assert.AreEqual(Text, seen.Cover, "The cover chosen is hidden: the first file Alice sees");
        Assert.IsNull(listed.Single().Cover, "The list gives only a cover chosen that Alice sees");
        CollectionAssert.AreEqual(new[] { Text }, Paths(items));
        Assert.AreEqual(1, items.Total);
        Assert.AreEqual(3, all.Total, "The owner still sees them all");
    }

    [TestMethod]
    public async Task VisitorsReadSharedCollectionsAndChangeNothing()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var ours = await CreateAsync(admin, new CollectionCreateInput("Ours", Shared: true, Paths: [Text]));
        await CreateAsync(admin, new CollectionCreateInput("Mine", Paths: [Text]));
        using (var open = await PutAsync(admin, $"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);

        var listed = await GetAsync<List<CollectionView>>(visitor, Url);
        using var create = await PostAsync(visitor, Url, new CollectionCreateInput("Theirs"));

        Assert.AreEqual(ours.Id, listed.Single().Id);
        Assert.IsFalse(RightCatalog.Find(Rights.EditCollections)!.GuestAllowed);
        Assert.IsTrue(
            create.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            $"{create.StatusCode}"
        );
    }

    [TestMethod]
    public async Task FilesThatAreNotTheLibrarysAreRefused()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var made = await CreateAsync(admin, new CollectionCreateInput("Holidays"));

        using var missing = await PostAsync(
            admin,
            $"{Url}/{made.Id}/items",
            new CollectionItemsInput([Text, "No.txt"])
        );
        using var folder = await PostAsync(admin, $"{Url}/{made.Id}/items", new CollectionItemsInput(["Media"]));
        using var none = await PostAsync(admin, $"{Url}/{made.Id}/items", new CollectionItemsInput([]));
        using var badCursor = await admin.GetAsync($"{Url}/{made.Id}/items?after=nope", Token);
        using var noName = await PostAsync(admin, Url, new CollectionCreateInput(null));
        var empty = await GetAsync<CollectionView>(admin, $"{Url}/{made.Id}");

        Assert.AreEqual(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, badCursor.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.AreEqual(0, empty.Count, "Nothing added");
    }

    [TestMethod]
    public async Task ARenamedFileStaysInItsCollection()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var made = await CreateAsync(admin, new CollectionCreateInput("Holidays", Paths: [Text, Photo]));

        using (var renamed = await PostAsync(admin, $"{V1}/files/rename", new RenameRequest(Photo, "beach.jpg")))
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        var items = await GetAsync<SearchResults>(admin, $"{Url}/{made.Id}/items");

        CollectionAssert.AreEqual(new[] { Text, "Media/beach.jpg" }, Paths(items));
    }

    /// <summary>
    /// An install before 2.1 has no collection tables, and its built-in groups lack the right: the update adds the
    /// tables and their indexes to the SQLite file, and gives the right to the Administrators and Users groups.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTablesAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "MissingFileCollectionItems";
                DROP TABLE "CollectionItems";
                DROP TABLE "Collections";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.EditCollections}';
                UPDATE "Tenants" SET "RightsRevision" = 23;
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
        var made = await CreateAsync(admin, new CollectionCreateInput("Holidays", Paths: [Text]));

        Assert.AreEqual(1, made.Count);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE name = 'IX_CollectionItems_CollectionId_Position'";
            Assert.AreEqual(1L, await command.ExecuteScalarAsync(Token), "The index of the order");
        }
        Assert.Contains(Rights.EditCollections, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.EditCollections, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.EditCollections, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }

    private static string[] Paths(SearchResults page) => [.. page.Items.Select(i => i.Path)];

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

    private async Task<CollectionView> CreateAsync(HttpClient client, CollectionCreateInput input)
    {
        using var response = await PostAsync(client, Url, input);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<CollectionView>(Json, Token))!;
    }

    private Task<HttpResponseMessage> PutAsync<T>(HttpClient client, string url, T input) =>
        client.PutAsJsonAsync(url, input, Json, Token);

    private Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string url, T input) =>
        client.PostAsJsonAsync(url, input, Json, Token);

    private async Task<TResult> PutOkAsync<TResult>(HttpClient client, string url, object input)
    {
        using var response = await client.PutAsJsonAsync(url, input, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<TResult>(Json, Token))!;
    }

    private async Task<TResult> PostOkAsync<TResult>(HttpClient client, string url, object input)
    {
        using var response = await client.PostAsJsonAsync(url, input, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<TResult>(Json, Token))!;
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
