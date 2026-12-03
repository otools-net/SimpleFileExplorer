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
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// The order an account keeps for a folder (agents/docs/features/folder-order.md): its routes, the browse route
/// listing a folder in it when asked, renames, rights and the update that brings it.
/// </summary>
[TestClass]
public sealed class FolderOrderTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/folder-order";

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
    public async Task AFolderKeepsItsOwnOrderUntilItIsForgotten()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        var none = await GetAsync<FolderOrderView>(admin, $"{Url}?path=Media");
        var set = await SendAsync(admin, HttpMethod.Put, new FolderOrderInput("Media/", "modified", true));
        var read = await GetAsync<FolderOrderView>(admin, $"{Url}?path=Media");
        var changed = await SendAsync(admin, HttpMethod.Put, new FolderOrderInput("Media", "Size"));
        var cleared = await SendAsync(admin, HttpMethod.Delete, null, "?path=Media");

        Assert.IsNull(none.Order);
        Assert.AreEqual(new FolderOrderView("Media", new ListingOrder(SortField.Modified, true)), set);
        Assert.AreEqual(set, read);
        Assert.AreEqual(new ListingOrder(SortField.Size), changed.Order, "One order per folder: replaced");
        Assert.IsNull(cleared.Order);
        Assert.IsNull((await GetAsync<FolderOrderView>(admin, $"{Url}?path=Media")).Order);
    }

    [TestMethod]
    public async Task OnlyAFolderSeenAndAFolderOrderAreKept()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var missing = await admin.PutAsJsonAsync(Url, new FolderOrderInput("Nowhere", "name"), Json, Token);
        using var file = await admin.PutAsJsonAsync(Url, new FolderOrderInput("RFile1.txt", "name"), Json, Token);
        using var searchOnly = await admin.PutAsJsonAsync(Url, new FolderOrderInput("Media", "duration"), Json, Token);
        using var unknown = await admin.PutAsJsonAsync(Url, new FolderOrderInput("Media", "colour"), Json, Token);

        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, file.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, searchOnly.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [TestMethod]
    public async Task BrowsingListsAFolderInItsOwnOrderWhenAsked()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await SendAsync(admin, HttpMethod.Put, new FolderOrderInput("", "size", true));

        var plain = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?sort=name");
        var own = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?sort=name&folderOrder=true");
        var other = await GetAsync<DirectoryListing>(admin, $"{V1}/browse?path=ChildDir&sort=name&folderOrder=true");

        Assert.AreEqual(new ListingOrder(SortField.Size, true), plain.FolderOrder, "Told even when not asked");
        CollectionAssert.AreEqual(
            plain.Items.Select(i => i.Name).ToList(),
            plain.Items.OrderBy(i => i.Kind != ItemKind.Directory).Select(i => i.Name).ToList(),
            "Not asked: the order of the request (by name, folders first)"
        );
        var files = own.Items.Where(i => i.Kind != ItemKind.Directory).ToList();
        CollectionAssert.AreEqual(
            files.OrderByDescending(i => i.Size).Select(i => i.Name).ToList(),
            files.Select(i => i.Name).ToList(),
            "Asked: by size, largest first"
        );
        Assert.IsNull(other.FolderOrder, "Another folder keeps none");
    }

    [TestMethod]
    public async Task EachAccountHasItsOwnAndTheyFollowARenamedFolder()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await SendAsync(admin, HttpMethod.Put, new FolderOrderInput("ChildDir", "modified"));

        using (
            var renamed = await admin.PostAsJsonAsync(
                $"{V1}/files/rename",
                new RenameRequest("ChildDir", "Kids"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode);
        }

        Assert.AreEqual(
            new ListingOrder(SortField.Modified),
            (await GetAsync<FolderOrderView>(admin, $"{Url}?path=Kids")).Order
        );
        Assert.IsNull((await GetAsync<FolderOrderView>(alice, $"{Url}?path=Kids")).Order, "Alice keeps none");
    }

    [TestMethod]
    public async Task VisitorsWithoutAnAccountKeepNone()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        using (
            var open = await admin.PutAsJsonAsync($"{V1}/access/tenant/guest-access", new { guestAccess = true }, Token)
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        }

        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);
        using var put = await visitor.PutAsJsonAsync(Url, new FolderOrderInput("Media", "size"), Json, Token);

        Assert.IsFalse(RightCatalog.Find(Rights.FolderOrder)!.GuestAllowed);
        Assert.IsTrue(
            put.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            put.StatusCode.ToString()
        );
    }

    /// <summary>
    /// An install before 2.1 has no FolderOrders table and its built-in groups lack the right: the update adds the table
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
                DROP TABLE "FolderOrders";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.FolderOrder}';
                UPDATE "Tenants" SET "RightsRevision" = 18;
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
        var set = await SendAsync(admin, HttpMethod.Put, new FolderOrderInput("Media", "type"));

        Assert.AreEqual(new ListingOrder(SortField.Type), set.Order);
        Assert.Contains(Rights.FolderOrder, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.FolderOrder, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.FolderOrder, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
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
        using (
            var created = await admin.PostAsJsonAsync(
                $"{V1}/access/users",
                new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id]),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        }

        var client = await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    private async Task<FolderOrderView> SendAsync(
        HttpClient client,
        HttpMethod method,
        FolderOrderInput? input,
        string query = ""
    )
    {
        using var request = new HttpRequestMessage(method, Url + query);
        if (input is not null)
            request.Content = JsonContent.Create(input, options: Json);
        using var response = await client.SendAsync(request, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FolderOrderView>(Json, Token))!;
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
