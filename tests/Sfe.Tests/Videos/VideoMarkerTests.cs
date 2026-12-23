using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.Videos;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Videos;

/// <summary>
/// Moments marked in videos (<c>api/videos/markers</c>): one's own and shared ones, rights, renames and deletes of the
/// video, deleted accounts, and the update that brings the table.
/// </summary>
[TestClass]
public sealed class VideoMarkerTests : VideoTestBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    private const string Url = $"{V1}/videos/markers";
    private const string Film = "Media/Film.mkv";

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void AddFilm() => Library.AddFile(Film, 100);

    [TestMethod]
    public async Task EachAccountSeesItsOwnMarkersAndTheSharedOnes()
    {
        var factory = Factory(withFfmpeg: false);
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");

        var mine = await AddAsync(admin, new MarkerInput(Film, 61.5, "  The storm  ", false));
        var shared = await AddAsync(admin, new MarkerInput(Film, 12, null, true));
        var hers = await AddAsync(alice, new MarkerInput(Film, 30, "Alice's", false));

        Assert.AreEqual(new MarkerView(mine.Id, 61.5, "The storm", false, true), mine);
        CollectionAssert.AreEqual(
            new[] { shared, mine },
            (await ListAsync(admin)).ToArray(),
            "By time; Alice's own is hers alone"
        );
        CollectionAssert.AreEqual(
            new[] { shared with { Editable = true }, hers },
            (await ListAsync(alice)).ToArray(),
            "Users may change shared markers"
        );

        using (var renamed = await admin.PatchAsJsonAsync($"{Url}/{mine.Id}", new MarkerUpdate(62, ""), Json, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode);
            Assert.AreEqual(new MarkerView(mine.Id, 62, null, false, true), await ReadAsync<MarkerView>(renamed));
        }
        using (var others = await alice.DeleteAsync($"{Url}/{mine.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, others.StatusCode, "Another account's marker isn't seen");
        using (var removed = await alice.DeleteAsync($"{Url}/{shared.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.HasCount(1, await ListAsync(admin));
    }

    [TestMethod]
    public async Task MarkersNeedTheirRightsAndValidTimes()
    {
        var factory = Factory(false, s => s["Sfe:Rights:Disabled:0"] = Rights.ShareMarkers);
        var admin = await ApiClients.SetUpAsync(factory, Token);
        using (
            var open = await admin.PutAsJsonAsync($"{V1}/access/tenant/guest-access", new { guestAccess = true }, Token)
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, open.StatusCode);
        }

        var visitor = ApiClients.Create(factory);

        Assert.AreEqual(HttpStatusCode.Forbidden, await StatusOfAddAsync(admin, new(Film, 1, null, true)));
        Assert.AreEqual(HttpStatusCode.BadRequest, await StatusOfAddAsync(admin, new(Film, -1, null, false)));
        Assert.AreEqual(HttpStatusCode.BadRequest, await StatusOfAddAsync(admin, new(Film, null, null, false)));
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            await StatusOfAddAsync(admin, new(Film, 1, new string('x', VideoMarker.MaxLabelLength + 1), false))
        );
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusOfAddAsync(admin, new("Media/gone.mkv", 1, null, false)));
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusOfAddAsync(admin, new("../x.mkv", 1, null, false)));
        var status = await StatusOfAddAsync(visitor, new(Film, 1, null, false));
        Assert.IsTrue(status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, status.ToString());
        Assert.IsFalse(RightCatalog.Find(Rights.ShareMarkers)!.GuestAllowed);

        await AddAsync(admin, new MarkerInput(Film, 5, null, false));
        using var listed = await visitor.GetAsync($"{Url}?path={Uri.EscapeDataString(Film)}", Token);
        Assert.AreEqual(HttpStatusCode.OK, listed.StatusCode, "Guests see shared markers");
        Assert.IsEmpty((await ReadAsync<List<MarkerView>>(listed))!);
    }

    [TestMethod]
    public async Task MarkersFollowARenamedVideoAndGoWithADeletedOneOrAccount()
    {
        var factory = Factory(withFfmpeg: false);
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await AddAsync(admin, new MarkerInput(Film, 10, "Kept", true));
        await AddAsync(alice, new MarkerInput(Film, 20, "Hers", false));

        using (
            var renamed = await admin.PostAsJsonAsync(
                $"{V1}/files/rename",
                new RenameRequest(Film, "Kept.mkv"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode);
        }

        Assert.AreEqual("Kept", (await ListAsync(admin, "Media/Kept.mkv")).Single().Label);

        var accounts = factory.Services.GetRequiredService<AccessService>();
        var aliceId = (await accounts.GetUsersAsync(null, Token)).Single(u => u.UserName == "alice").Id;
        var cleanup = (await LibraryAsync(factory)).Services.GetRequiredService<FavouriteCleanup>();
        CollectionAssert.Contains((await cleanup.AccountsAsync(Token)).ToList(), aliceId);
        Assert.IsGreaterThan(0, await cleanup.RemoveAccountAsync(aliceId, Token));
        CollectionAssert.DoesNotContain((await cleanup.AccountsAsync(Token)).ToList(), aliceId);

        using (
            var deleted = await admin.PostAsJsonAsync(
                $"{V1}/files/delete",
                new DeleteRequest(["Media/Kept.mkv"]),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, deleted.StatusCode);
        }

        Library.AddFile("Media/Kept.mkv", 10);
        Assert.IsEmpty(await ListAsync(admin, "Media/Kept.mkv"), "A new file of the same name has none");
    }

    /// <summary>
    /// An install before 2.1 has no markers table, and its built-in groups lack the right: the update adds the table
    /// and its indexes to the SQLite file, and gives the right to the Administrators and Users groups.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTableAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(Library))
            await ApiClients.SetUpAsync(factory, Token);
        await using (var connection = new SqliteConnection(Library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "VideoMarkers";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.ShareMarkers}';
                UPDATE "Tenants" SET "RightsRevision" = 26;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory(withFfmpeg: false);
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var added = await AddAsync(admin, new MarkerInput(Film, 3, null, true));

        Assert.AreEqual(3, added.Seconds);
        await using (var connection = new SqliteConnection(Library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master "
                + "WHERE name IN ('IX_VideoMarkers_FileId_UserId', 'IX_VideoMarkers_UserId')";
            Assert.AreEqual(2L, await command.ExecuteScalarAsync(Token), "Its indexes");
        }
        Assert.Contains(Rights.ShareMarkers, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.ShareMarkers, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.ShareMarkers, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }

    private async Task<MarkerView> AddAsync(HttpClient client, MarkerInput input)
    {
        using var response = await client.PostAsJsonAsync(Url, input, Json, Token);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await ReadAsync<MarkerView>(response))!;
    }

    private async Task<HttpStatusCode> StatusOfAddAsync(HttpClient client, MarkerInput input)
    {
        using var response = await client.PostAsJsonAsync(Url, input, Json, Token);
        return response.StatusCode;
    }

    private Task<List<MarkerView>> ListAsync(HttpClient client, string path = Film) =>
        GetAsync<List<MarkerView>>(client, $"{Url}?path={Uri.EscapeDataString(path)}");

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await ReadAsync<T>(response))!;
    }

    private async Task<T?> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json, Token);

    private async Task<TenantHost> LibraryAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        return (await factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token))!;
    }

    private async Task<HttpClient> AccountAsync(WebApplicationFactory<Program> factory, HttpClient admin, string name)
    {
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        var input = new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id]);
        using (var created = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token))
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        return await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
    }
}
