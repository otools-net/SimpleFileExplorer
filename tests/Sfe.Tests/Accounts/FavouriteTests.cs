using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.FileRating;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Each account's favourites (agents/docs/features/favourites-and-ratings.md): the routes, listings and searches
/// showing them, renames and deletes, rights, and the update that brings them and the ratings.
/// </summary>
[TestClass]
public sealed class FavouriteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/favourites";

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
    public async Task AFileIsAddedToTheFavouritesAndTakenOut()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var added = await SetAsync(admin, new FavouriteInput("RFile1.txt", true));
        var again = await SetAsync(admin, new FavouriteInput("RFile1.txt", true));
        var listed = await GetAsync<DirectoryListing>(admin, $"{V1}/browse");
        var removed = await SetAsync(admin, new FavouriteInput("RFile1.txt", false));
        var gone = await GetAsync<DirectoryListing>(admin, $"{V1}/browse");

        Assert.AreEqual(new FavouriteView("RFile1.txt", true), added);
        Assert.AreEqual(new FavouriteView("RFile1.txt", true), again, "Twice is once");
        Assert.IsTrue(listed.Items.Single(i => i.Name == "RFile1.txt").Favourite);
        Assert.AreEqual(new FavouriteView("RFile1.txt", false), removed);
        Assert.IsNull(gone.Items.Single(i => i.Name == "RFile1.txt").Favourite);
    }

    [TestMethod]
    public async Task OnlyFilesOfTheLibraryAreTaken()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var missing = await PutAsync(admin, Url, new FavouriteInput("Nowhere.txt", true));
        using var folder = await PutAsync(admin, Url, new FavouriteInput("Media", true));
        using var nothing = await PutAsync(admin, Url, new FavouriteInput("RFile1.txt"));
        using var unknownInBatch = await PutAsync(
            admin,
            $"{Url}/batch",
            new FavouritesInput(["RFile1.txt", "Nowhere.txt"], true)
        );
        var tooLong = Enumerable.Repeat("RFile1.txt", MarkTargets.MaxFilesPerChange + 1).ToList();
        using var overLimit = await PutAsync(admin, $"{Url}/batch", new FavouritesInput(tooLong, true));

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknownInBatch.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, overLimit.StatusCode);
        var listed = await GetAsync<DirectoryListing>(admin, $"{V1}/browse");
        Assert.IsNull(listed.Items.Single(i => i.Name == "RFile1.txt").Favourite, "A refused batch changes nothing");
    }

    [TestMethod]
    public async Task ListingsAndSearchesShowTheAccountsOwnFavourites()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await SetManyAsync(admin, new FavouritesInput(["Media/photo.jpg", "RFile1.txt"], true));
        await SetAsync(alice, new FavouriteInput("Media/Episode 2.mkv", true));

        var adminMedia = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=Media");
        var aliceMedia = await GetAsync<DirectoryListing>(alice, $"{V1}/browse?path=Media");
        var adminFavourites = await GetAsync<SearchResults>(admin, $"{V1}/search?q=fav:yes");
        var aliceFavourites = await GetAsync<SearchResults>(alice, $"{V1}/search?q=fav:yes");

        Assert.IsTrue(adminMedia.Items.Single(i => i.Name == "photo.jpg").Favourite);
        Assert.IsNull(aliceMedia.Items.Single(i => i.Name == "photo.jpg").Favourite, "Alice has her own");
        Assert.IsTrue(aliceMedia.Items.Single(i => i.Name == "Episode 2.mkv").Favourite);
        CollectionAssert.AreEquivalent(
            new[] { "Media/photo.jpg", "RFile1.txt" },
            adminFavourites.Items.Select(i => i.Path).ToArray()
        );
        Assert.IsTrue(adminFavourites.Items.All(i => i.Favourite == true), "Search results carry them too");
        Assert.AreEqual("Media/Episode 2.mkv", aliceFavourites.Items.Single().Path);
    }

    [TestMethod]
    public async Task FavouritesFollowARenamedFileAndGoWithADeletedOne()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await SetManyAsync(admin, new FavouritesInput(["RFile1.txt", "ChildDir/AFile1.txt"], true));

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
    public async Task AnswersOfOneItemCarryTheAskersFavourite()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await SetAsync(admin, new FavouriteInput("RFile1.txt", true));

        using var renamed = await PostAsync(admin, $"{V1}/files/rename", new RenameRequest("RFile1.txt", "Kept.txt"));
        Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        var item = (await renamed.Content.ReadFromJsonAsync<LibraryItem>(Json, Token))!;
        var properties = await GetAsync<ItemProperties>(admin, $"{V1}/files/properties?path=Kept.txt");
        var other = await GetAsync<ItemProperties>(admin, $"{V1}/files/properties?path=RFile2");

        Assert.IsTrue(item.Favourite, "A renamed tile keeps its heart");
        Assert.IsTrue(properties.Item.Favourite);
        Assert.IsNull(other.Item.Favourite);
    }

    [TestMethod]
    public async Task ADeletedAccountsFavouritesLeaveTheIndex()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await SetAsync(alice, new FavouriteInput("RFile1.txt", true));
        await SetAsync(admin, new FavouriteInput("RFile1.txt", true));
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var users = await accounts.GetUsersAsync(null, Token);
        var aliceId = users.Single(u => u.UserName == "alice").Id;
        var adminId = users.Single(u => u.UserName == ApiClients.AdminName).Id;
        var cleanup = (await LibraryAsync(factory)).Services.GetRequiredService<FavouriteCleanup>();
        CollectionAssert.Contains((await cleanup.AccountsAsync(Token)).ToList(), aliceId);

        using (var deleted = await admin.DeleteAsync($"{V1}/access/users/{aliceId}", Token))
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        var left = await AccountsWithoutAsync(cleanup, aliceId);

        CollectionAssert.AreEquivalent(new[] { adminId }, left.ToArray());
    }

    [TestMethod]
    public async Task ASpaceStartingForgetsTheFavouritesOfAccountsDeletedWhileItWasStopped()
    {
        const int GoneAccount = 999_999;
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await SetAsync(admin, new FavouriteInput("RFile2", true));
        var library = await LibraryAsync(factory);
        var change = new FavouriteChange(["RFile1.txt"], true);
        await library.Services.GetRequiredService<FavouriteService>().SetAsync(GoneAccount, change, Token);
        var registry = factory.Services.GetRequiredService<TenantRegistry>();

        await registry.StopAsync(library.Tenant.Id);
        var restarted = (await registry.GetAsync(library.Tenant.Id, Token))!;
        var left = await AccountsWithoutAsync(restarted.Services.GetRequiredService<FavouriteCleanup>(), GoneAccount);

        Assert.HasCount(1, left, "The administrator's stay");
    }

    [TestMethod]
    public async Task TaggingEveryMatchOfAFavouritesSearchTagsTheAccountsFavourites()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await SetManyAsync(admin, new FavouritesInput(["Media/photo.jpg", "RFile1.txt"], true));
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
    public async Task VisitorsWithoutAnAccountHaveNoFavourites()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        await SetAsync(admin, new FavouriteInput("RFile1.txt", true));
        using (var open = await PutAsync(admin, $"{V1}/access/tenant/guest-access", new { guestAccess = true }))
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);

        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        using var put = await PutAsync(visitor, Url, new FavouriteInput("RFile1.txt", true));
        var favourites = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=fav:yes");
        var others = await GetAsync<SearchResults>(visitor, $"{V1}/search?q=fav:no RFile1");

        Assert.IsFalse(RightCatalog.Find(Rights.Favourites)!.GuestAllowed);
        Assert.IsTrue(
            put.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            put.StatusCode.ToString()
        );
        Assert.IsEmpty(favourites.Items, "Nobody's favourites");
        Assert.AreEqual("RFile1.txt", others.Items.Single().Path);
    }

    /// <summary>
    /// An install before 2.1 has no favourites tables nor rating columns, and its built-in groups lack the rights: the
    /// update adds the tables, the columns and the indexes to the SQLite file, and gives both rights to the
    /// Administrators and Users groups.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTableTheColumnsAndTheRights()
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
                DROP TABLE "MissingFileFavourites";
                DROP TABLE "TrashFavourites";
                DROP INDEX "IX_Files_Rating";
                ALTER TABLE "Files" DROP COLUMN "Rating";
                ALTER TABLE "MissingFiles" DROP COLUMN "Rating";
                ALTER TABLE "TrashEntries" DROP COLUMN "Ratings";
                DELETE FROM "GroupRights" WHERE "Right" IN ('{Rights.Favourites}', '{Rights.RateFiles}');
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
        var favourite = await SetAsync(admin, new FavouriteInput("RFile1.txt", true));
        using var rated = await PutAsync(admin, $"{V1}/file-ratings", new RatingInput("RFile1.txt", 2));
        var sorted = await GetAsync<SearchResults>(admin, $"{V1}/search?q=&sort=rating&desc=true");

        Assert.IsTrue(favourite.Favourite);
        Assert.AreEqual(HttpStatusCode.OK, rated.StatusCode, await rated.Content.ReadAsStringAsync(Token));
        Assert.AreEqual("RFile1.txt", sorted.Items[0].Path);
        Assert.AreEqual(2, sorted.Items[0].Rating);
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = 'IX_Files_Rating'";
            Assert.AreEqual(1L, await command.ExecuteScalarAsync(Token), "The index of the rating sort");
            command.CommandText = """
                SELECT COUNT(*) FROM sqlite_master
                WHERE name IN ('MissingFileFavourites', 'TrashFavourites', 'IX_TrashFavourites_UserId')
                """;
            Assert.AreEqual(3L, await command.ExecuteScalarAsync(Token), "The favourites kept for missing files");
        }
        foreach (var right in new[] { Rights.Favourites, Rights.RateFiles })
        {
            Assert.Contains(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
            Assert.Contains(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
            Assert.DoesNotContain(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
        }
    }

    private async Task<TenantHost> LibraryAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        return (await factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token))!;
    }

    /// <summary>The accounts with favourites in the index, once <paramref name="userId"/>'s are gone.</summary>
    private async Task<IReadOnlySet<int>> AccountsWithoutAsync(FavouriteCleanup cleanup, int userId)
    {
        var limit = DateTime.UtcNow + SlowWork.Limit(10);
        while (true)
        {
            var accounts = await cleanup.AccountsAsync(Token);
            if (!accounts.Contains(userId))
                return accounts;
            if (DateTime.UtcNow > limit)
                Assert.Fail($"The favourites of account {userId} are still there");
            await Task.Delay(50, Token);
        }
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

    private async Task<FavouriteView> SetAsync(HttpClient client, FavouriteInput input)
    {
        using var response = await PutAsync(client, Url, input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FavouriteView>(Json, Token))!;
    }

    private async Task<List<FavouriteView>> SetManyAsync(HttpClient client, FavouritesInput input)
    {
        using var response = await PutAsync(client, $"{Url}/batch", input);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<List<FavouriteView>>(Json, Token))!;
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
