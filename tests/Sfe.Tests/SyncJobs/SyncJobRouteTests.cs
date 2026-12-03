using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.SyncJobs;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>
/// Saved sync jobs through <c>api/sync-jobs</c>: who may, the words and places refused, then runs copying new files,
/// replacing those changed at the source, leaving alone those changed at the target, and taking as is those already
/// there.
/// </summary>
[TestClass]
public sealed class SyncJobRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly FakeProvider _provider = new();
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private FakeAccount _account = null!;
    private int _adminId;
    private int _bobId;
    private int _id;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients
            .CreateFactory(_library)
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services => services.AddSingleton<IConnectionProvider>(_provider))
            );
        _admin = await ApiClients.SetUpAsync(_factory, Cancel);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Cancel)).Single().Id;
        var users = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Users, Cancel))!.Id;
        _adminId = (await accounts.GetServerAdminIdsAsync(Cancel)).Single();
        var bob = await accounts.CreateUserAsync(
            new("bob", Password: "bob-password-1", GroupIds: [users]),
            null,
            Cancel
        );
        _bobId = bob.Value!.Id;
        _account = _provider.Account("acct").WithFolder("Photos/Backup").WithFile("Photos/a.txt", "text a");
        _id = await CreateConnectionAsync(_adminId);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task OnlyThoseWhoManageSyncJobsSeeThem()
    {
        using var bob = await ApiClients.SignInAsync(_factory, "bob", "bob-password-1", Cancel);

        using var list = await bob.GetAsync($"{V1}/sync-jobs", Cancel);
        using var create = await bob.PostAsJsonAsync(
            $"{V1}/sync-jobs",
            ToConnection("ChildDir", "Backup"),
            Json,
            Cancel
        );

        Assert.AreEqual(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [TestMethod]
    public async Task WrongWordsAndPlacesAreRefused()
    {
        var bobs = await CreateConnectionAsync(_bobId);
        using var nested = await SaveAsync(new SyncJobInput("x", Library("ChildDir"), Library("ChildDir/Sub")));
        using var other = await SaveAsync(ToConnection("ChildDir", "Backup") with { Target = new(bobs, "") });
        _provider.Capabilities = _provider.Capabilities with { OwnTrash = false };
        using var noTrash = await SaveAsync(ToConnection("ChildDir", "Backup"));
        using var ticked = await SaveAsync(ToConnection("ChildDir", "Backup") with { ForGoodAllowed = true });

        Assert.AreEqual(HttpStatusCode.BadRequest, nested.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, other.StatusCode, "Another account's connection");
        Assert.AreEqual(HttpStatusCode.BadRequest, noTrash.StatusCode);
        StringAssert.Contains(await noTrash.Content.ReadAsStringAsync(Cancel), "forGoodAllowed");
        Assert.AreEqual(HttpStatusCode.Created, ticked.StatusCode, await ticked.Content.ReadAsStringAsync(Cancel));
    }

    [TestMethod]
    public async Task ARunCopiesTheNewFilesThenNothingWhileNothingChanged()
    {
        var job = await CreateAsync(ToConnection("ChildDir", "Backup"));

        var first = await RunToEndAsync(job.Id);
        var calls = _account.Calls.Count;
        var second = await RunToEndAsync(job.Id);

        Assert.IsTrue(_account.Exists("Photos/Backup/AFile1.txt"));
        Assert.IsTrue(_account.Exists("Photos/Backup/AFile2"));
        StringAssert.Contains(first.LastSummary, "2 copied, 0 replaced, 0 already there");
        StringAssert.Contains(second.LastSummary, "0 copied, 0 replaced, 2 already there");
        Assert.IsFalse(
            _account.Calls.Skip(calls).Any(c => c.StartsWith("upload", StringComparison.Ordinal)),
            "Nothing written again"
        );
        var runs = await _admin.GetFromJsonAsync<TaskRunPage>($"{V1}/tasks/runs?task=sync", Json, Cancel);
        Assert.HasCount(2, runs!.Runs);
        Assert.AreEqual(job.Name, runs.Runs[0].Path);
    }

    [TestMethod]
    public async Task AFileChangedAtTheSourceIsReplacedOneChangedAtTheTargetIsLeftAlone()
    {
        var job = await CreateAsync(ToConnection("ChildDir", "Backup"));
        await RunToEndAsync(job.Id);
        await File.WriteAllTextAsync(Path.Combine(_library.Root, "ChildDir", "AFile1.txt"), "changed here", Cancel);
        _account.WithFile("Photos/Backup/AFile2", "changed there");

        var after = await RunToEndAsync(job.Id);

        Assert.AreEqual("changed here", _account.TextOf("Photos/Backup/AFile1.txt"));
        Assert.Contains("Photos/Backup/AFile1.txt", _account.Trash, "The old one in the target's trash");
        Assert.AreEqual("changed there", _account.TextOf("Photos/Backup/AFile2"));
        StringAssert.Contains(after.LastSummary, "0 copied, 1 replaced, 0 already there, 1 changed at the target");
    }

    [TestMethod]
    public async Task FilesAlreadyThereAreTakenAsTheJobsOwnAndFoldersAreMade()
    {
        Directory.CreateDirectory(Path.Combine(_library.Root, "Synced"));
        await File.WriteAllTextAsync(Path.Combine(_library.Root, "Synced", "a.txt"), "text a", Cancel);
        _account.WithFile("Photos/Backup/b.txt", "text b");
        var job = await CreateAsync(new SyncJobInput("Down", new SyncPlace(_id, ""), Library("Synced")));

        var run = await RunToEndAsync(job.Id);

        StringAssert.Contains(run.LastSummary, "1 copied, 0 replaced, 1 already there");
        Assert.AreEqual(
            "text b",
            await File.ReadAllTextAsync(Path.Combine(_library.Root, "Synced", "Backup", "b.txt"), Cancel)
        );
    }

    [TestMethod]
    public async Task AMissingFolderStopsTheRun()
    {
        var job = await CreateAsync(ToConnection("ChildDir", "Backup"));
        Directory.Delete(Path.Combine(_library.Root, "ChildDir"), recursive: true);

        var run = await RunToEndAsync(job.Id);

        StringAssert.Contains(run.LastSummary, "Stopped: The folder to copy, “ChildDir”, was not found.");
    }

    [TestMethod]
    public async Task ARunningJobIsNeitherChangedNorRunAgainAndCanBeCancelled()
    {
        var job = await CreateAsync(new SyncJobInput("Down", new SyncPlace(_id, ""), Library("ChildDir")));
        _account.HoldReads = new SemaphoreSlim(0);

        using (var started = await _admin.PostAsync($"{V1}/sync-jobs/{job.Id}/run", null, Cancel))
        {
            Assert.AreEqual(
                HttpStatusCode.Accepted,
                started.StatusCode,
                await started.Content.ReadAsStringAsync(Cancel)
            );
        }
        using var again = await _admin.PostAsync($"{V1}/sync-jobs/{job.Id}/run", null, Cancel);
        using var change = await _admin.PutAsJsonAsync(
            $"{V1}/sync-jobs/{job.Id}",
            ToConnection("ChildDir", "Backup"),
            Json,
            Cancel
        );
        using var delete = await _admin.DeleteAsync($"{V1}/sync-jobs/{job.Id}", Cancel);
        using var cancel = await _admin.PostAsync($"{V1}/sync-jobs/{job.Id}/cancel", null, Cancel);
        _account.HoldReads.Release();
        var ended = await EndedAsync(job.Id);
        using var notRunning = await _admin.PostAsync($"{V1}/sync-jobs/{job.Id}/cancel", null, Cancel);

        Assert.AreEqual(HttpStatusCode.Conflict, again.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, change.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.AreEqual(HttpStatusCode.Accepted, cancel.StatusCode);
        StringAssert.EndsWith(ended.LastSummary, "Cancelled.");
        Assert.AreEqual(HttpStatusCode.Conflict, notRunning.StatusCode);
    }

    /// <summary>
    /// An install of 1.86.0 has no sync tables and its Administrators lack the right: the update adds the tables to
    /// the SQLite file and gives the right to the Administrators only.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTablesAndTheRight()
    {
        TestLibrary.RequireSqlite();
        await _factory.DisposeAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "SyncRecords";
                DROP TABLE "SyncJobs";
                DELETE FROM "GroupRights" WHERE "Right" = '{Rights.ManageSync}';
                UPDATE "Tenants" SET "RightsRevision" = 16;
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.85.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }
        SqliteConnection.ClearAllPools();

        _factory = ApiClients.CreateFactory(_library);
        await ApiClients.MigrateAsync(_factory, Cancel);
        using var admin = await ApiClients.SignInAsync(
            _factory,
            ApiClients.AdminName,
            ApiClients.AdminPassword,
            Cancel
        );
        using var saved = await admin.PostAsJsonAsync(
            $"{V1}/sync-jobs",
            new SyncJobInput("Local", Library("ChildDir"), Library("Media")),
            Json,
            Cancel
        );
        var groups = await admin.GetFromJsonAsync<List<GroupInfo>>($"{V1}/access/groups", Json, Cancel);

        Assert.AreEqual(HttpStatusCode.Created, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        Assert.IsNotNull(groups);
        Assert.Contains(Rights.ManageSync, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
        Assert.DoesNotContain(Rights.ManageSync, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
    }

    private async Task<SyncJobView> RunToEndAsync(int id)
    {
        using var response = await _admin.PostAsync($"{V1}/sync-jobs/{id}/run", null, Cancel);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        var started = await response.Content.ReadFromJsonAsync<SyncJobView>(Json, Cancel);
        Assert.IsNotNull(started!.Run);
        return await EndedAsync(id);
    }

    private async Task<SyncJobView> EndedAsync(int id)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var job = (await _admin.GetFromJsonAsync<SyncJobView>($"{V1}/sync-jobs/{id}", Json, Cancel))!;
            if (job.Run is null)
                return job;
            Assert.IsLessThan(until, DateTime.UtcNow, "The run did not end");
            await Task.Delay(50, Cancel);
        }
    }

    private async Task<SyncJobView> CreateAsync(SyncJobInput input)
    {
        using var response = await SaveAsync(input);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<SyncJobView>(Json, Cancel))!;
    }

    private Task<HttpResponseMessage> SaveAsync(SyncJobInput input) =>
        _admin.PostAsJsonAsync($"{V1}/sync-jobs", input, Json, Cancel);

    private SyncJobInput ToConnection(string folder, string target) =>
        new("Up", Library(folder), new SyncPlace(_id, target));

    private static SyncPlace Library(string folder) => new(null, folder);

    private async Task<int> CreateConnectionAsync(int ownerId)
    {
        var made = await _factory
            .Services.GetRequiredService<ConnectionService>()
            .CreateAsync(
                new(
                    FakeProvider.FakeKind,
                    $"Files {ownerId}",
                    ConnectionLevel.Account,
                    OwnerId: ownerId,
                    RootPath: "Photos"
                ),
                new ConnectionGrant("acct", "acct@fake", "id:acct"),
                ownerId,
                Cancel
            );
        return made.Value!.Id;
    }
}
