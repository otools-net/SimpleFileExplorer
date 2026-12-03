using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>
/// Sync jobs that mirror (step 7.2a2): deletes after the walk, to the target's trash; names left out; the guards
/// holding deletes (an unread source folder, a source found empty, the job's limits) until allowed; dry runs listing
/// what a run would do, paged, writing nothing.
/// </summary>
[TestClass]
public sealed class SyncMirrorRouteTests
{
    private readonly FakeProvider _provider = new();
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private SyncJobsApi _jobs = null!;
    private FakeAccount _account = null!;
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
        var admin = await ApiClients.SetUpAsync(_factory, Cancel);
        _jobs = new SyncJobsApi(admin, Cancel);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var adminId = (await accounts.GetServerAdminIdsAsync(Cancel)).Single();
        _account = _provider.Account("acct").WithFolder("Photos/Backup");
        _id = await CreateConnectionAsync(adminId);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AMirrorDeletesWhatTheSourceNoLongerHasToTheTrash()
    {
        _account.WithFile("Photos/Backup/Old.txt", "old").WithFile("Photos/Backup/OldDir/x.txt", "x");
        var job = await _jobs.CreateAsync(Mirror("ChildDir"));

        var run = await _jobs.RunToEndAsync(job.Id);

        StringAssert.Contains(run.LastSummary, "2 copied, 0 replaced, 2 deleted, 0 already there.");
        Assert.IsFalse(_account.Exists("Photos/Backup/Old.txt"));
        Assert.IsFalse(_account.Exists("Photos/Backup/OldDir"));
        Assert.Contains("Photos/Backup/Old.txt", _account.Trash);
        Assert.Contains("Photos/Backup/OldDir", _account.Trash);
        Assert.IsTrue(_account.Exists("Photos/Backup/AFile1.txt"));
        Assert.AreEqual(2, run.LastSourceFiles);
    }

    [TestMethod]
    public async Task NamesLeftOutAreNeitherCopiedNorDeleted()
    {
        await File.WriteAllTextAsync(SourceFile("ChildDir/scratch.tmp"), "scratch", Cancel);
        _account
            .WithFile("Photos/Backup/notes.tmp", "kept")
            .WithFile("Photos/Backup/Mixed/a.bin", "deleted")
            .WithFile("Photos/Backup/Mixed/b.tmp", "kept");
        var job = await _jobs.CreateAsync(Mirror("ChildDir") with { Exclusions = ["*.tmp", "  "] });

        var run = await _jobs.RunToEndAsync(job.Id);

        CollectionAssert.AreEqual(new[] { "*.tmp" }, run.Exclusions.ToArray());
        Assert.IsFalse(_account.Exists("Photos/Backup/scratch.tmp"), "Left out at the source");
        Assert.IsTrue(_account.Exists("Photos/Backup/notes.tmp"), "Left out at the target");
        Assert.IsTrue(_account.Exists("Photos/Backup/Mixed/b.tmp"), "Its folder stays for it");
        Assert.IsFalse(_account.Exists("Photos/Backup/Mixed/a.bin"));
        StringAssert.Contains(run.LastSummary, "2 copied, 0 replaced, 1 deleted, 0 already there, 1 excluded.");
    }

    [TestMethod]
    public async Task TooManyDeletesAreHeldUntilTheRunIsToldToGoAhead()
    {
        Directory.CreateDirectory(SourceFile("Many"));
        for (var i = 0; i < 12; i++)
            await File.WriteAllTextAsync(SourceFile($"Many/f{i}.txt"), $"file {i}", Cancel);
        var job = await _jobs.CreateAsync(Mirror("Many"));
        await _jobs.RunToEndAsync(job.Id);
        for (var i = 1; i < 12; i++)
            File.Delete(SourceFile($"Many/f{i}.txt"));

        var held = await _jobs.RunToEndAsync(job.Id);
        var allowed = await _jobs.RunToEndAsync(job.Id, "allowDeletes=true");

        StringAssert.Contains(
            held.LastSummary,
            "Nothing was deleted: it would delete 11 of the target's 12 files, over the job's limit of 50 %."
        );
        StringAssert.Contains(allowed.LastSummary, "11 deleted");
        Assert.IsTrue(_account.Exists("Photos/Backup/f0.txt"));
        Assert.IsFalse(_account.Exists("Photos/Backup/f1.txt"));
    }

    [TestMethod]
    public async Task ASourceFoundEmptyDeletesNothingAndTheJobsCountHoldsAnyDelete()
    {
        var job = await _jobs.CreateAsync(Mirror("ChildDir"));
        await _jobs.RunToEndAsync(job.Id);
        File.Delete(SourceFile("ChildDir/AFile1.txt"));
        File.Delete(SourceFile("ChildDir/AFile2"));

        var empty = await _jobs.RunToEndAsync(job.Id);
        var again = await _jobs.RunToEndAsync(job.Id);
        var counted = await _jobs.CreateAsync(Mirror("Synced") with { Name = "Counted", DeleteLimitCount = 0 });
        Directory.CreateDirectory(SourceFile("Synced"));
        await File.WriteAllTextAsync(SourceFile("Synced/a.txt"), "a", Cancel);
        var limited = await _jobs.RunToEndAsync(counted.Id);

        StringAssert.Contains(
            empty.LastSummary,
            "Nothing was deleted: the source has no files while its last run saw 2"
        );
        StringAssert.Contains(again.LastSummary, "Nothing was deleted: the source has no files", "The measure is kept");
        Assert.IsTrue(_account.Exists("Photos/Backup/AFile1.txt"));
        StringAssert.Contains(limited.LastSummary, "it would delete 2 files, over the job's limit of 0.");
    }

    [TestMethod]
    public async Task AFolderOfTheSourceNotReadDeletesNothing()
    {
        _account.WithFile("Photos/Src/b.txt", "b").WithFile("Photos/Src/Sub/a.txt", "a");
        Directory.CreateDirectory(SourceFile("Mirror"));
        await File.WriteAllTextAsync(SourceFile("Mirror/old.txt"), "old", Cancel);
        var job = await _jobs.CreateAsync(
            new SyncJobInput("Down", new SyncPlace(_id, "Src"), new SyncPlace(null, "Mirror"), SyncMode.Mirror)
        );
        // Every time: the connection's index lists it too.
        _account.FailNext("list Src/Sub", RemoteErrorKind.Refused, times: 1000);

        var run = await _jobs.RunToEndAsync(job.Id);

        StringAssert.Contains(
            run.LastSummary,
            "Nothing was deleted: a folder of the source could not be read",
            string.Join(", ", _account.Calls)
        );
        Assert.IsTrue(File.Exists(SourceFile("Mirror/old.txt")));
        Assert.IsTrue(File.Exists(SourceFile("Mirror/b.txt")), "The rest is copied");
        Assert.IsNull(run.LastSourceFiles, "Not a full walk");
    }

    [TestMethod]
    public async Task ADryRunListsWhatARunWouldDoPagedAndWritesNothing()
    {
        _account.WithFile("Photos/Backup/Old.txt", "old").WithFile("Photos/Backup/AFile2", "another one");
        var job = await _jobs.CreateAsync(Mirror("ChildDir"));

        var run = await _jobs.RunToEndAsync(job.Id, "dryRun=true");
        var first = await _jobs.DryRunPageAsync(job.Id, "limit=2");
        var second = await _jobs.DryRunPageAsync(job.Id, $"after={first.Next}&limit=2");
        var calls = _account.Calls;

        Assert.IsNull(run.LastSummary, "A dry run is not the job's last run");
        StringAssert.Contains(first.Summary, "(a dry run, nothing written)");
        StringAssert.Contains(first.Summary, "1 to copy, 1 to replace, 1 to delete, 0 already there.");
        Assert.HasCount(2, first.Items);
        Assert.IsNotNull(first.Next);
        Assert.HasCount(1, second.Items);
        Assert.IsNull(second.Next);
        var all = first.Items.Concat(second.Items).Select(i => $"{i.Action} {i.Path}").Order().ToList();
        CollectionAssert.AreEqual(new[] { "Copy AFile1.txt", "Delete Old.txt", "Replace AFile2" }, all);
        Assert.IsTrue(_account.Exists("Photos/Backup/Old.txt"));
        Assert.IsFalse(_account.Exists("Photos/Backup/AFile1.txt"));
        Assert.IsFalse(calls.Any(c => c.StartsWith("upload", StringComparison.Ordinal) || c.StartsWith("delete")));
    }

    [TestMethod]
    public async Task AChangedJobForgetsItsDryRunAndWrongWordsAreRefused()
    {
        var job = await _jobs.CreateAsync(Mirror("ChildDir"));
        await _jobs.RunToEndAsync(job.Id, "dryRun=true");
        using var before = await _jobs.DryRunAsync(job.Id);

        using var changed = await _jobs.UpdateAsync(job.Id, Mirror("ChildDir") with { Name = "Other" });
        using var after = await _jobs.DryRunAsync(job.Id);
        using var pattern = await _jobs.SaveAsync(Mirror("ChildDir") with { Exclusions = ["a\\b"] });
        using var share = await _jobs.SaveAsync(Mirror("ChildDir") with { DeleteLimitPercent = 0 });

        Assert.AreEqual(HttpStatusCode.OK, before.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, after.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, pattern.StatusCode);
        StringAssert.Contains(await pattern.Content.ReadAsStringAsync(Cancel), "exclusions");
        Assert.AreEqual(HttpStatusCode.BadRequest, share.StatusCode);
    }

    /// <summary>An index of 7.2a1 (sync tables without the mirror's columns) gets them on SQLite.</summary>
    [TestMethod]
    public async Task AnIndexWithoutTheMirrorsColumnsGetsThem()
    {
        TestLibrary.RequireSqlite();
        await _factory.DisposeAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE "SyncJobs" DROP COLUMN "Exclusions";
                ALTER TABLE "SyncJobs" DROP COLUMN "DeleteLimitPercent";
                ALTER TABLE "SyncJobs" DROP COLUMN "DeleteLimitCount";
                ALTER TABLE "SyncJobs" DROP COLUMN "LastSourceFiles";
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }
        SqliteConnection.ClearAllPools();

        _factory = ApiClients.CreateFactory(_library);
        using var admin = await ApiClients.SignInAsync(
            _factory,
            ApiClients.AdminName,
            ApiClients.AdminPassword,
            Cancel
        );
        var jobs = new SyncJobsApi(admin, Cancel);
        var input = new SyncJobInput("Local", new(null, "ChildDir"), new(null, "Media"), SyncMode.Mirror)
        {
            Exclusions = ["*.tmp"],
            DeleteLimitPercent = 20,
        };
        var job = await jobs.CreateAsync(input);
        var run = await jobs.RunToEndAsync(job.Id);

        Assert.AreEqual((20, 2L), (run.DeleteLimitPercent, run.LastSourceFiles));
    }

    private string SourceFile(string path) => Path.Combine(_library.Root, path);

    private SyncJobInput Mirror(string folder) =>
        new("Up", new SyncPlace(null, folder), new SyncPlace(_id, "Backup"), SyncMode.Mirror);

    private async Task<int> CreateConnectionAsync(int ownerId)
    {
        var made = await _factory
            .Services.GetRequiredService<ConnectionService>()
            .CreateAsync(
                new(FakeProvider.FakeKind, "Files", ConnectionLevel.Account, OwnerId: ownerId, RootPath: "Photos"),
                new ConnectionGrant("acct", "acct@fake", "id:acct"),
                ownerId,
                Cancel
            );
        return made.Value!.Id;
    }
}
