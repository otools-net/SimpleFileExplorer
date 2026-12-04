using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>Each account's recent files in a library: recorded, newest first, capped, following renames.</summary>
[TestClass]
public sealed class RecentFileTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private const string Url = $"{V1}/me/recent-files";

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
    public async Task TheLastOpenedComesFirstOnce()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        await RecordAsync(admin, "RFile1.txt");
        await RecordAsync(admin, "Media/photo.jpg");
        await RecordAsync(admin, "/RFile1.txt");
        var files = await ListAsync(admin);

        CollectionAssert.AreEqual(new[] { "RFile1.txt", "Media/photo.jpg" }, files.Select(f => f.Path).ToArray());
        Assert.AreEqual("photo.jpg", files[1].Name);
        Assert.AreEqual("jpg", files[1].Extension);
        Assert.AreEqual("image", JsonSerializer.Serialize(files[1].Kind, Json).Trim('"'));
        Assert.IsTrue(files.All(f => f.Exists));
        Assert.IsTrue(files[0].OpenedAt >= files[1].OpenedAt);
    }

    [TestMethod]
    [DataRow("Media", DisplayName = "a folder")]
    [DataRow("Nowhere.txt", DisplayName = "missing")]
    [DataRow("../Root/RFile1.txt", DisplayName = "outside")]
    [DataRow("", DisplayName = "the root")]
    public async Task OnlyAFileOfTheLibraryIsRecorded(string path)
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);

        using var response = await admin.PostAsJsonAsync(Url, new RecentFileInput(path), Json, Token);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.IsEmpty(await ListAsync(admin));
    }

    [TestMethod]
    public async Task OnlyTheLastFiftyAreKept()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var userId = await UserIdAsync(admin);
        var service = factory.Services.GetRequiredService<RecentFileService>();

        for (var i = 0; i < RecentFileService.MaxFiles + 5; i++)
            await service.RecordAsync(userId, 1, $"File {i}.txt", Token);
        var files = await service.GetAsync(userId, 1, Token);

        Assert.HasCount(RecentFileService.MaxFiles, files);
        Assert.AreEqual($"File {RecentFileService.MaxFiles + 4}.txt", files[0].Path);
        Assert.AreEqual("File 5.txt", files[^1].Path);
    }

    /// <summary>
    /// Two devices of one account opening files at once: each record reads the list, then moves, adds and trims
    /// rows another record may have just changed or deleted. None fails, and the list stays capped and without
    /// duplicates.
    /// </summary>
    [TestMethod]
    public async Task FilesOpenedAtOnceByOneAccountAreAllRecorded()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var userId = await UserIdAsync(admin);
        var service = factory.Services.GetRequiredService<RecentFileService>();

        await RecentFileRaces.RecordAtOnceAsync(service, userId, 1, Token);
    }

    [TestMethod]
    public async Task AFileOpenedAfterTheClockWentBackStillComesFirst()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var userId = await UserIdAsync(admin);
        var clock = new SettableTime();
        var service = new RecentFileService(
            factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>(),
            clock
        );

        await service.RecordAsync(userId, 1, "a.txt", Token);
        clock.Now -= TimeSpan.FromMinutes(5); // a time sync
        await service.RecordAsync(userId, 1, "b.txt", Token);
        await service.RecordAsync(userId, 1, "a.txt", Token);
        var paths = (await service.GetAsync(userId, 1, Token)).Select(f => f.Path).ToList();

        CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, paths);
    }

    [TestMethod]
    public async Task FilesFollowRenamesAndShowMissingOnceDeleted()
    {
        var admin = await ApiClients.SetUpAsync(Factory(), Token);
        await RecordAsync(admin, "Media/photo.jpg");
        await RecordAsync(admin, "Media/Episode 2.mkv");
        await RecordAsync(admin, "RFile1.txt");

        await PostAsync(admin, $"{V1}/files/rename", new RenameRequest("Media", "Videos"));
        await PostAsync(admin, $"{V1}/files/rename", new RenameRequest("RFile1.txt", "Notes.txt"));
        File.Delete(_library.FullPath("Videos/Episode 2.mkv"));
        var files = await ListAsync(admin);

        CollectionAssert.AreEqual(
            new[] { "Notes.txt", "Videos/Episode 2.mkv", "Videos/photo.jpg" },
            files.Select(f => f.Path).ToArray()
        );
        CollectionAssert.AreEqual(new[] { true, false, true }, files.Select(f => f.Exists).ToArray());
    }

    [TestMethod]
    public async Task EachAccountHasItsOwnAndCanForgetThem()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var alice = await AccountAsync(factory, admin, "alice");
        await RecordAsync(admin, "RFile1.txt");
        await RecordAsync(alice, "Media/photo.jpg");

        using (var cleared = await admin.DeleteAsync(Url, Token))
            Assert.AreEqual(HttpStatusCode.NoContent, cleared.StatusCode);

        Assert.IsEmpty(await ListAsync(admin));
        Assert.AreEqual("Media/photo.jpg", (await ListAsync(alice)).Single().Path);
    }

    [TestMethod]
    public async Task VisitorsWithoutAnAccountHaveNone()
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

        using var get = await visitor.GetAsync(Url, Token);
        using var post = await visitor.PostAsJsonAsync(Url, new RecentFileInput("RFile1.txt"), Json, Token);

        Assert.IsFalse(RightCatalog.Find(Rights.RecentFiles)!.GuestAllowed);
        Assert.IsTrue(get.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"{get.StatusCode}");
        Assert.IsTrue(post.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"{post.StatusCode}");
    }

    /// <summary>
    /// An install of 1.85.0 has no RecentFiles table and its built-in groups lack the right: the update adds the table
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
                DROP TABLE "RecentFiles";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.RecentFiles}';
                UPDATE "Tenants" SET "RightsRevision" = 15;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.85.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        await RecordAsync(admin, "RFile1.txt");
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups");

        Assert.AreEqual("RFile1.txt", (await ListAsync(admin)).Single().Path);
        Assert.Contains(Rights.RecentFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.Contains(Rights.RecentFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.RecentFiles, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
    }

    private sealed class SettableTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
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
        await PostAsync(
            admin,
            $"{V1}/access/users",
            new UserInput(name, Password: $"{name}-password", GroupIds: [users.Id])
        );
        var client = await ApiClients.SignInAsync(factory, name, $"{name}-password", Token);
        _disposables.Add(client);
        return client;
    }

    private async Task<int> UserIdAsync(HttpClient client) =>
        (await GetAsync<JsonObject>(client, $"{V1}/config"))["user"]!["id"]!.GetValue<int>();

    private async Task RecordAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsJsonAsync(Url, new RecentFileInput(path), Json, Token);
        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private async Task PostAsync<T>(HttpClient client, string url, T body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Json, Token);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync(Token)}");
    }

    private Task<List<RecentFileView>> ListAsync(HttpClient client) => GetAsync<List<RecentFileView>>(client, Url);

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
