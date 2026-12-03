using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Transfers.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>
/// Saved sync jobs (<see cref="SyncJobStore"/>), their record (<see cref="SyncRecords"/>) and the comparison of a
/// file with it (<see cref="SyncDecision"/>).
/// </summary>
[TestClass]
public sealed class SyncJobStoreTests
{
    private static readonly DateTime Then = new(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;
    private SyncJobStore Store => _services.Get<SyncJobStore>();
    private SyncRecords Records => _services.Get<SyncRecords>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AJobIsSavedWithItsFoldersAsStored()
    {
        var (job, errors) = await Store.CreateAsync(Input(" Photos ", "Media//", "Backup/Media"), 7, Token);

        Assert.IsNull(errors);
        var saved = await Store.GetAsync(job!.Id, Token);
        Assert.AreEqual(
            ("Photos", "Media", "Backup/Media", 7),
            (saved!.Name, saved.SourcePath, saved.TargetPath, saved.OwnerId)
        );
        Assert.AreEqual(SyncMode.Copy, saved.Mode);
        Assert.IsNull(saved.LastRun);
    }

    [TestMethod]
    public async Task WrongWordsAreRefusedByField()
    {
        Assert.IsTrue((await ErrorsAsync(Input("", "Media", "Backup"))).ContainsKey("name"));
        Assert.IsTrue((await ErrorsAsync(Input("x", "../up", "Backup"))).ContainsKey("source.path"));
        Assert.IsTrue((await ErrorsAsync(Input("x", "Media", "Media/Copies"))).ContainsKey("target.path"));
        Assert.IsTrue((await ErrorsAsync(Input("x", "Media/Copies", "media"))).ContainsKey("target.path"));
        Assert.IsTrue((await ErrorsAsync(Input("x", "", "Backup"))).ContainsKey("target.path"), "The root holds all");
        Assert.IsNull(SyncJobStore.Check(Input("x", "Media", "Backup") with { Mode = SyncMode.Mirror }));
        Assert.IsTrue((await ErrorsAsync(Input("x", "M", "B") with { Mode = (SyncMode)7 })).ContainsKey("mode"));
        var many = Enumerable.Range(0, SyncExclusions.MaxPatterns + 1).Select(i => $"*.{i}").ToList();
        Assert.IsTrue((await ErrorsAsync(Input("x", "M", "B") with { Exclusions = many })).ContainsKey("exclusions"));
        Assert.IsTrue(
            (await ErrorsAsync(Input("x", "M", "B") with { DeleteLimitPercent = 101 })).ContainsKey(
                "deleteLimitPercent"
            )
        );
        Assert.IsTrue(
            (await ErrorsAsync(Input("x", "M", "B") with { DeleteLimitCount = -1 })).ContainsKey("deleteLimitCount")
        );
        var places = Input("x", "Media", "Media") with { Target = new SyncPlace(3, "Media") };
        Assert.IsNull(SyncJobStore.Check(places), "The same path in another place");
    }

    [TestMethod]
    public async Task ChangingAJobsFoldersForgetsWhatItWrote()
    {
        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await RecordAsync(job!.Id, "", "a.jpg");

        await Store.UpdateAsync(job.Id, Input("Pictures", "Media", "Backup"), Token);
        Assert.AreEqual(1, await Records.CountAsync(job.Id, Token), "A new name keeps the record");
        await Store.UpdateAsync(job.Id, Input("Pictures", "Media", "Elsewhere"), Token);
        Assert.AreEqual(0, await Records.CountAsync(job.Id, Token));

        await RecordAsync(job.Id, "", "b.jpg");
        Assert.IsTrue(await Store.DeleteAsync(job.Id, Token));
        Assert.AreEqual(0, await Records.CountAsync(job.Id, Token));
        Assert.IsFalse(await Store.DeleteAsync(job.Id, Token));
    }

    [TestMethod]
    public async Task RecordsAreReadOneFolderAtATimeAndForgotten()
    {
        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await RecordAsync(job!.Id, "", "a.jpg");
        await RecordAsync(job.Id, "Trips", "b.jpg");
        await RecordAsync(job.Id, "Trips", "c.jpg");

        var trips = await Records.FolderAsync(job.Id, "Trips", StringComparer.OrdinalIgnoreCase, Token);
        CollectionAssert.AreEquivalent(new[] { "b.jpg", "c.jpg" }, trips.Keys.ToArray());
        Assert.IsTrue(trips.ContainsKey("B.JPG"), "Names compare as the source compares them");
        Assert.IsEmpty(await Records.FolderAsync(job.Id, "trips", StringComparer.Ordinal, Token));

        await Records.ForgetAsync([trips["b.jpg"]], Token);
        Assert.AreEqual(2, await Records.CountAsync(job.Id, Token));
    }

    [TestMethod]
    public async Task AFolderDeletedForgetsTheRecordsOfAllItHeld()
    {
        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await RecordAsync(job!.Id, "Trips", "a.jpg");
        await RecordAsync(job.Id, "Trips/2024", "b.jpg");
        await RecordAsync(job.Id, "Trips 2", "c.jpg");

        await Records.ForgetFolderAsync(job.Id, "Trips", Token);

        Assert.AreEqual(1, await Records.CountAsync(job.Id, Token), "“Trips 2” stays");
    }

    [TestMethod]
    public async Task ARunsEndKeepsTheSourcesFilesOnlyWhenCounted()
    {
        var (job, _) = await Store.CreateAsync(
            Input("Photos", "Media", "Backup") with
            {
                Exclusions = [" *.tmp ", "", "Cache/**"],
                DeleteLimitCount = 5,
            },
            7,
            Token
        );

        await Store.RecordRunAsync(job!.Id, "first", 12, Token);
        await Store.RecordRunAsync(job.Id, "second", null, Token);

        var saved = await Store.GetAsync(job.Id, Token);
        Assert.AreEqual(("second", 12L), (saved!.LastSummary, saved.LastSourceFiles));
        Assert.AreEqual("*.tmp\nCache/**", saved.Exclusions);
        Assert.AreEqual(((int?)null, (int?)5), (saved.DeleteLimitPercent, saved.DeleteLimitCount));
        await Store.UpdateAsync(job.Id, Input("Photos", "Media", "Elsewhere"), Token);
        Assert.IsNull((await Store.GetAsync(job.Id, Token))!.LastSourceFiles, "New places, a new measure");
    }

    [TestMethod]
    public async Task RecordingAgainChangesTheRowOfTheFile()
    {
        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await RecordAsync(job!.Id, "", "a.jpg");
        var known = (await Records.FolderAsync(job.Id, "", StringComparer.Ordinal, Token))["a.jpg"];

        var source = File("a.jpg", 20, Then.AddDays(1), "new");
        await Records.SaveAsync(job.Id, "", (source, File("a.jpg", 20, Then.AddDays(2), null)), known, Token);

        var row = (await Records.FolderAsync(job.Id, "", StringComparer.Ordinal, Token))["a.jpg"];
        Assert.AreEqual((known.Id, 20L, "new", 20L), (row.Id, row.SourceSize, row.SourceHash, row.TargetSize));
        Assert.AreEqual(1, await Records.CountAsync(job.Id, Token));
    }

    [TestMethod]
    public async Task AnExistingSqliteIndexGetsTheSyncTables()
    {
        TestLibrary.RequireSqlite();
        // The index as 1.x created it.
        await using (var db = await DbAsync())
        {
            await db.Database.ExecuteSqlAsync($"DROP TABLE SyncRecords", Token);
            await db.Database.ExecuteSqlAsync($"DROP TABLE SyncJobs", Token);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);

        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await RecordAsync(job!.Id, "Trips", "b.jpg");
        Assert.AreEqual(1, await Records.CountAsync(job.Id, Token));
    }

    [TestMethod]
    public async Task AnExistingSqliteIndexGetsTheScheduleJobColumn()
    {
        TestLibrary.RequireSqlite();
        // TaskSchedules as 2.0 before 7.2b created it.
        await using (var db = await DbAsync())
            await db.Database.ExecuteSqlAsync($"ALTER TABLE TaskSchedules DROP COLUMN JobId", Token);

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);

        var (job, _) = await Store.CreateAsync(Input("Photos", "Media", "Backup"), 7, Token);
        await using (var db = await DbAsync())
        {
            db.TaskSchedules.Add(new() { Task = Core.Tasks.BackgroundTaskKind.Sync, JobId = job!.Id });
            await db.SaveChangesAsync(Token);
        }
        await Store.DeleteAsync(job.Id, Token);
        await using (var db = await DbAsync())
            Assert.AreEqual(0, await db.TaskSchedules.CountAsync(Token), "The job's schedules go with it");
    }

    [TestMethod]
    public void ANewFileIsCopiedAndOneOfTheSameSizeAlreadyThereIsTakenAsIs()
    {
        var source = File("a.jpg", 10, Then, "h1");

        Assert.AreEqual(SyncAction.Copy, SyncDecision.Decide(source, null, null, sameHashes: true));
        Assert.AreEqual(SyncAction.Adopt, Decide(source, File("a.jpg", 10, Then.AddDays(3), "h1"), null));
        Assert.AreEqual(SyncAction.Replace, Decide(source, File("a.jpg", 10, Then, "h2"), null));
        Assert.AreEqual(SyncAction.Replace, Decide(source, File("a.jpg", 11, Then, null), null));
        Assert.AreEqual(
            SyncAction.Adopt,
            SyncDecision.Decide(source, File("a.jpg", 10, Then, "other kind"), null, sameHashes: false),
            "Hashes of two kinds don't compare: the size decides"
        );
        Assert.AreEqual(SyncAction.Conflict, Decide(source, Folder("a.jpg"), null));
    }

    [TestMethod]
    public void TheRecordTellsWhichSideChanged()
    {
        var record = new SyncRecord
        {
            Name = "a.jpg",
            SourceSize = 10,
            SourceModified = Then,
            TargetSize = 10,
            TargetModified = Then.AddHours(1),
            TargetHash = "t1",
        };
        var target = File("a.jpg", 10, Then.AddHours(1), "t1");

        Assert.AreEqual(SyncAction.Unchanged, Decide(File("a.jpg", 10, Then.AddSeconds(1), null), target, record));
        Assert.AreEqual(SyncAction.Replace, Decide(File("a.jpg", 10, Then.AddMinutes(1), null), target, record));
        Assert.AreEqual(SyncAction.Replace, Decide(File("a.jpg", 12, Then, null), target, record));
        Assert.AreEqual(
            SyncAction.Unchanged,
            Decide(File("a.jpg", 10, Then, null), target with { Modified = Then.AddDays(1) }, record),
            "The target's hash compares, not its date"
        );
        Assert.AreEqual(
            SyncAction.Conflict,
            Decide(File("a.jpg", 12, Then.AddMinutes(1), null), target with { Hash = "t2" }, record),
            "Changed at the target since: left alone"
        );
        Assert.AreEqual(
            SyncAction.Adopt,
            Decide(File("a.jpg", 10, Then.AddMinutes(1), null), target with { Hash = "t2" }, record),
            "Changed on both sides to the same size, no hash to tell: taken as is"
        );
    }

    private static SyncAction Decide(TransferEntry source, TransferEntry target, SyncRecord? record) =>
        SyncDecision.Decide(source, target, record, sameHashes: true);

    private async Task<Dictionary<string, string[]>> ErrorsAsync(SyncJobInput input) =>
        (await Store.CreateAsync(input, 7, Token)).Errors ?? [];

    private Task RecordAsync(int jobId, string folder, string name)
    {
        var file = File(name, 10, Then, null);
        return Records.SaveAsync(jobId, folder, (file, file), null, Token);
    }

    private Task<SfeDbContext> DbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);

    private static SyncJobInput Input(string name, string source, string target) =>
        new(name, new SyncPlace(null, source), new SyncPlace(null, target));

    private static TransferEntry File(string name, long size, DateTime modified, string? hash) =>
        new(name, name, false, size, modified, hash);

    private static TransferEntry Folder(string name) => new(name, name, true);
}
