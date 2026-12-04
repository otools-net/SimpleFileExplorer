using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Saved searches: quick links that run a search in a folder (agents/docs/features/quick-links.md), through HTTP and
/// <see cref="QuickLinkService"/>.
/// </summary>
[TestClass]
public sealed class SearchLinkTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/quick-links";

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
    public async Task SavesSearchesBesideTheLinksToFoldersAndFiles()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await AddPathsAsync(admin, ["Media"]);

        await SaveAsync(admin, new QuickLinkSearchAdd("Holidays", " holiday ", "Media", "modified", true));
        var links = await SaveAsync(admin, new QuickLinkSearchAdd("Everything", "e:mp4", Position: 0));

        CollectionAssert.AreEqual(
            new[] { ("Everything", ""), ("Media", "Media"), ("Holidays", "Media") },
            links.Select(l => (l.Name, l.Path)).ToArray()
        );
        var holidays = links[2];
        Assert.AreEqual("holiday", holidays.Query, "Kept as typed, without the spaces around it");
        Assert.AreEqual(new ListingOrder(SortField.Modified, true), holidays.Order);
        Assert.AreEqual(ItemKind.Directory, holidays.Kind, "Clients that don't know search links open the folder");
        Assert.IsTrue(holidays.Exists);
        Assert.IsNull(links[0].Order, "No sort: the search's default");
        Assert.IsNull(links[1].Query, "The folder's link is no search");
        Assert.AreEqual(3, links.Select(l => l.Id).Distinct().Count());
        CollectionAssert.AreEqual(
            links.Select(l => l.Id).ToArray(),
            (await ListAsync(admin)).Select(l => l.Id).ToArray()
        );
    }

    [TestMethod]
    public async Task ASearchInAFolderIsNotTheFoldersLink()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await SaveAsync(admin, new QuickLinkSearchAdd("Pictures", "e:jpg", "Media"));
        await SaveAsync(admin, new QuickLinkSearchAdd("Pictures again", "e:jpg", "Media"));

        var added = await AddPathsAsync(admin, ["Media"]);
        using var removed = await admin.DeleteAsync($"{Url}?path=Media", Token);
        var left = await ReadAsync(removed);

        Assert.HasCount(3, added, "Two searches of the same folder and the folder's own link");
        CollectionAssert.AreEqual(new[] { "Pictures", "Pictures again" }, left.Select(l => l.Name).ToArray());
    }

    [TestMethod]
    public async Task RenamesMovesAndRemovesASearchByItsId()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await AddPathsAsync(admin, ["Media", "ChildDir"]);
        var saved = (await SaveAsync(admin, new QuickLinkSearchAdd("Old name", "photo"))).Last();

        using var renamed = await admin.PatchAsJsonAsync(
            $"{Url}/{saved.Id}",
            new QuickLinkRename(" New "),
            Json,
            Token
        );
        var afterRename = await ReadAsync(renamed);
        using var moved = await admin.PostAsJsonAsync(Url, new QuickLinkAdd(null, 0, [saved.Id]), Json, Token);
        var afterMove = await ReadAsync(moved);
        using var removed = await admin.DeleteAsync($"{Url}?id={saved.Id}", Token);
        var afterRemove = await ReadAsync(removed);

        Assert.AreEqual("New", afterRename.Last().Name);
        Assert.AreEqual("photo", afterRename.Last().Query);
        CollectionAssert.AreEqual(new[] { "New", "Media", "ChildDir" }, afterMove.Select(l => l.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Media", "ChildDir" }, afterRemove.Select(l => l.Path).ToArray());
    }

    [TestMethod]
    public async Task OnlyASearchOfTheAccountsOwnListIsRenamed()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var folder = (await AddPathsAsync(admin, ["Media"])).Single();
        var other = (await SaveAsync(admin, new QuickLinkSearchAdd("Mine", "photo"))).Last();
        var users = await TokenClients.GroupAsync(admin, BuiltInGroup.Users, Token);
        await TokenClients.CreateUserAsync(admin, "alice", [users.Id], Token);
        var alice = await ApiClients.SignInAsync(factory, "alice", "alice-password", Token);
        _disposables.Add(alice);

        using var folderRename = await admin.PatchAsJsonAsync(
            $"{Url}/{folder.Id}",
            new QuickLinkRename("X"),
            Json,
            Token
        );
        using var othersRename = await alice.PatchAsJsonAsync(
            $"{Url}/{other.Id}",
            new QuickLinkRename("X"),
            Json,
            Token
        );
        using var othersRemove = await alice.DeleteAsync($"{Url}?id={other.Id}", Token);
        using var othersMove = await alice.PostAsJsonAsync(Url, new QuickLinkAdd(null, 0, [other.Id]), Json, Token);

        Assert.AreEqual(HttpStatusCode.NotFound, folderRename.StatusCode, "A folder's link is named after the folder");
        Assert.AreEqual(HttpStatusCode.NotFound, othersRename.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, othersRemove.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, othersMove.StatusCode);
        Assert.AreEqual("Mine", (await ListAsync(admin)).Last().Name);
    }

    [TestMethod]
    public async Task ASearchTheSearchRouteRefusesIsRefusedTheSameWay()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var tooLong = new string('a', SearchQuery.MaxLength + 1);

        using var search = await admin.GetAsync($"{V1}/search?q={tooLong}", Token);
        using var saved = await admin.PostAsJsonAsync(
            $"{Url}/search",
            new QuickLinkSearchAdd("Long", tooLong),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, search.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, saved.StatusCode);
        CollectionAssert.AreEqual((await ProblemAsync(search)).Errors["q"], (await ProblemAsync(saved)).Errors["q"]);
        Assert.IsEmpty(await ListAsync(admin));
    }

    [TestMethod]
    [DataRow("", "photo", null, "name", DisplayName = "no name")]
    [DataRow("a\tb", "photo", null, "name", DisplayName = "a control character in the name")]
    [DataRow("Photos", "  ", null, "query", DisplayName = "no search")]
    [DataRow("Photos", "photo", "colour", "sort", DisplayName = "an unknown sort")]
    [DataRow("Photos", "photo", "1", "sort", DisplayName = "a number for a sort")]
    public async Task RefusesWhatCanNotBeSaved(string name, string query, string? sort, string field)
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var response = await admin.PostAsJsonAsync(
            $"{Url}/search",
            new QuickLinkSearchAdd(name, query, Sort: sort),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.IsTrue((await ProblemAsync(response)).Errors.ContainsKey(field));
    }

    [TestMethod]
    public async Task ANameHasAtMostAHundredCharacters()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var longest = new string('n', QuickLink.MaxNameLength);

        var saved = await SaveAsync(admin, new QuickLinkSearchAdd(longest, "photo"));
        using var refused = await admin.PatchAsJsonAsync(
            $"{Url}/{saved[0].Id}",
            new QuickLinkRename(longest + "n"),
            Json,
            Token
        );

        Assert.AreEqual(longest, saved[0].Name);
        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [TestMethod]
    [DataRow("Nowhere", DisplayName = "missing")]
    [DataRow("RFile1.txt", DisplayName = "a file")]
    [DataRow("../outside", DisplayName = "outside the root")]
    public async Task SearchesOnlyAFolderOfTheLibrary(string path)
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var response = await admin.PostAsJsonAsync(
            $"{Url}/search",
            new QuickLinkSearchAdd("Somewhere", "photo", path),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task SearchesCountInTheLimitOfTheList()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        var folders = Enumerable.Range(0, QuickLinkService.MaxLinks - 1).Select(i => $"Many/{i:000}").ToList();
        foreach (var folder in folders)
            Directory.CreateDirectory(_library.FullPath(folder));
        await AddPathsAsync(admin, folders);

        await SaveAsync(admin, new QuickLinkSearchAdd("The last one", "photo"));
        using var search = await admin.PostAsJsonAsync($"{Url}/search", new QuickLinkSearchAdd("No", "x"), Json, Token);
        using var folderLink = await admin.PostAsJsonAsync(Url, new QuickLinkAdd(["Media"], null), Json, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, search.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, folderLink.StatusCode);
        Assert.HasCount(QuickLinkService.MaxLinks, await ListAsync(admin));
    }

    [TestMethod]
    public async Task ASearchFollowsItsFolderWhenSfeMovesIt()
    {
        var factory = Factory();
        await ApiClients.SetUpAsync(factory, Token);
        var service = factory.Services.GetRequiredService<QuickLinkService>();
        var (userId, tenantId) = await AdminAsync(factory);
        var search = new SavedSearch("Pictures", "e:jpg", null);
        await service.AddAsync(
            userId,
            tenantId,
            [new QuickLinkEntry("ChildDir", true) { Search = search }, new QuickLinkEntry("ChildDir", true)],
            null,
            Token
        );

        await service.MovePathsAsync(tenantId, "ChildDir", "Kids", Token);
        var links = await service.GetAsync(userId, tenantId, Token);

        CollectionAssert.AreEqual(new[] { "Kids", "Kids" }, links.Select(l => l.Path).ToArray());
        Assert.AreEqual(search, links[0].Search);
        Assert.IsNull(links[1].Search);
    }

    /// <summary>
    /// An install before 2.1 has no columns for searches: SQLite gets them at start, its links stay as they were, and
    /// searches can be saved.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallKeepsItsLinksAndSavesSearches()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await AddPathsAsync(await ApiClients.SetUpAsync(factory, Token), ["Media", "RFile1.txt"]);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                ALTER TABLE "QuickLinks" DROP COLUMN "Query";
                ALTER TABLE "QuickLinks" DROP COLUMN "Name";
                ALTER TABLE "QuickLinks" DROP COLUMN "Sort";
                ALTER TABLE "QuickLinks" DROP COLUMN "Descending";
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '2.0.0-beta.1'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        var before = await ListAsync(admin);
        var after = await SaveAsync(admin, new QuickLinkSearchAdd("Photos", "photo"));

        CollectionAssert.AreEqual(new[] { "Media", "RFile1.txt" }, before.Select(l => l.Path).ToArray());
        Assert.IsTrue(before.All(l => l.Query is null));
        Assert.AreEqual(ItemKind.File, before[1].Kind);
        CollectionAssert.AreEqual(new[] { null, null, "photo" }, after.Select(l => l.Query).ToArray());
    }

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        return factory;
    }

    private async Task<(int UserId, int TenantId)> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var access = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await access.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var user = (await access.GetUsersAsync(tenant, Token)).Single(u => u.UserName == ApiClients.AdminName);
        return (user.Id, tenant);
    }

    private async Task<List<QuickLinkView>> AddPathsAsync(HttpClient client, IReadOnlyList<string> paths)
    {
        using var response = await client.PostAsJsonAsync(Url, new QuickLinkAdd(paths, null), Json, Token);
        return await ReadAsync(response);
    }

    private async Task<List<QuickLinkView>> SaveAsync(HttpClient client, QuickLinkSearchAdd input)
    {
        using var response = await client.PostAsJsonAsync($"{Url}/search", input, Json, Token);
        return await ReadAsync(response);
    }

    private async Task<List<QuickLinkView>> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Url, Token);
        return await ReadAsync(response);
    }

    private async Task<List<QuickLinkView>> ReadAsync(HttpResponseMessage response)
    {
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<QuickLinkView>>(Json, Token))!;
    }

    private async Task<HttpValidationProblemDetails> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json, Token))!;
}
