using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// The photo details columns of the index (agents/docs/features/photo-details.md): filled by scans for new and changed
/// files, by the "Read photo details" task for files indexed before, with the file's own rating taken only once and
/// never over SFE's; and the columns an existing SQLite index gets.
/// </summary>
[TestClass]
public sealed class PhotoDetailsScanTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        TestSamples.CopyPhotoTo("exif-gps-xmp.jpg", _library.FullPath("Photos/tram.jpg"));
        TestSamples.CopyPhotoTo("exif-local-iptc.jpg", _library.FullPath("Photos/harbour.jpg"));
        TestSamples.CopyPhotoTo("quicktime-keys.mov", _library.FullPath("Photos/clip.mov"));
        _services = await CoreServices.CreateAsync(_library);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AScanFillsTheColumnsOfNewPicturesAndVideos()
    {
        await ScanAsync();

        var tram = await RowAsync("Photos/tram.jpg");
        Assert.AreEqual(new DateTime(2024, 7, 14, 10, 30, 15), tram.TakenAt);
        Assert.AreEqual((short)60, tram.TakenAtOffset);
        Assert.AreEqual("SFE Optics", tram.CameraMake);
        Assert.AreEqual("Test X100", tram.CameraModel);
        Assert.AreEqual(38.714, tram.Latitude!.Value, 1e-6);
        Assert.AreEqual(-9.139333, tram.Longitude!.Value, 1e-6);
        Assert.AreEqual(3200, tram.Iso);
        Assert.AreEqual(PhotoDetailsReader.Version, tram.DetailsVersion);
        Assert.AreEqual(4, tram.Rating, "A new file takes the rating written in it.");
        var harbour = await RowAsync("Photos/harbour.jpg");
        Assert.AreEqual(new DateTime(2023, 1, 2, 14, 5, 9), harbour.TakenAt);
        Assert.IsNull(harbour.TakenAtOffset);
        Assert.AreEqual(2, harbour.Rating);
        Assert.AreEqual("Pocket 2", (await RowAsync("Photos/clip.mov")).CameraModel);
        var text = await RowAsync("Media/photo.jpg");
        Assert.AreEqual(PhotoDetailsReader.Version, text.DetailsVersion, "Read, nothing found: not read again.");
        Assert.IsNull(text.TakenAt);
        Assert.IsNull((await RowAsync("RFile1.txt")).DetailsVersion, "Not a picture: never read.");
    }

    [TestMethod]
    public async Task AChangedFileIsReadAgainAndKeepsTheRatingGivenInSfe()
    {
        await ScanAsync();
        await SetRatingAsync("Photos/tram.jpg", 1);
        TestSamples.CopyTo("testsrc-160x120.jpg", _library.FullPath("Photos/tram.jpg"));

        await ScanAsync();

        var tram = await RowAsync("Photos/tram.jpg");
        Assert.IsNull(tram.TakenAt);
        Assert.IsNull(tram.CameraModel);
        Assert.IsNull(tram.Latitude);
        Assert.AreEqual(PhotoDetailsReader.Version, tram.DetailsVersion);
        Assert.AreEqual(1, tram.Rating);
    }

    [TestMethod]
    public async Task TheTaskReadsFilesIndexedBeforeAndTakesTheirRatingOnce()
    {
        await ScanAsync();
        await ForgetDetailsAsync();
        var task = _services.Get<PhotoDetailsTask>();

        await RunAsync(task, TaskTrigger.Manual);

        var tram = await RowAsync("Photos/tram.jpg");
        Assert.AreEqual(new DateTime(2024, 7, 14, 10, 30, 15), tram.TakenAt);
        Assert.AreEqual(4, tram.Rating);
        Assert.AreEqual(2, (await RowAsync("Photos/harbour.jpg")).Rating);
        // The three samples and the library's four pictures and videos (text named as media).
        Assert.AreEqual(new PhotoDetailsStatus(false, 7, 7, task.Status.Started), task.Status);
        var run = (
            await _services.Get<TaskHistory>().ListAsync(BackgroundTaskKind.PhotoDetails, null, 10, Token)
        ).Runs.Single();
        Assert.AreEqual(BackgroundTaskKind.PhotoDetails, run.Task);
        Assert.AreEqual(TaskOutcome.Completed, run.Outcome);
        Assert.AreEqual("7 of 7 photos and videos read", run.Summary);
        Assert.IsFalse(await _services.Get<PhotoDetailsBackfill>().AnyDueAsync(Token));

        // Someone takes the stars away in SFE: the file's own rating doesn't come back when it is read again.
        await SetRatingAsync("Photos/tram.jpg", null);
        File.SetLastWriteTimeUtc(_library.FullPath("Photos/tram.jpg"), DateTime.UtcNow.AddMinutes(1));
        await ScanAsync();
        Assert.IsNull((await RowAsync("Photos/tram.jpg")).Rating);
    }

    [TestMethod]
    public async Task TheTaskNeverOverwritesARatingGivenInSfe()
    {
        await ScanAsync();
        await ForgetDetailsAsync();
        await SetRatingAsync("Photos/tram.jpg", 2);

        await RunAsync(_services.Get<PhotoDetailsTask>(), TaskTrigger.Manual);

        Assert.AreEqual(2, (await RowAsync("Photos/tram.jpg")).Rating);
    }

    [TestMethod]
    public async Task TheTaskPassesFilesItCannotOpenAndTriesThemNextTime()
    {
        await ScanAsync();
        await ForgetDetailsAsync();
        File.Delete(_library.FullPath("Photos/harbour.jpg"));

        await RunAsync(_services.Get<PhotoDetailsTask>(), TaskTrigger.Manual);

        Assert.IsNull((await RowAsync("Photos/harbour.jpg")).DetailsVersion);
        Assert.AreEqual(PhotoDetailsReader.Version, (await RowAsync("Photos/tram.jpg")).DetailsVersion);
        Assert.AreEqual(1, await _services.Get<PhotoDetailsBackfill>().CountDueAsync(Token));
    }

    [TestMethod]
    public async Task TheTaskStartsByItselfOnlyWhenFilesAreDue()
    {
        await ScanAsync();
        var task = _services.Get<PhotoDetailsTask>();

        await task.StartWhenDueAsync(Token);
        await task.Completion;
        Assert.IsNull(task.Status.Started, "Nothing due after a scan: no run.");

        await ForgetDetailsAsync();
        await task.StartWhenDueAsync(Token);
        await task.Completion;
        var run = (
            await _services.Get<TaskHistory>().ListAsync(BackgroundTaskKind.PhotoDetails, null, 10, Token)
        ).Runs.Single();
        Assert.AreEqual(TaskTrigger.Automatic, run.Trigger);
        Assert.IsNotNull((await RowAsync("Photos/clip.mov")).TakenAt);
    }

    [TestMethod]
    public async Task TheTaskIsListedStartedAndCancelledWithTheOthers()
    {
        var tasks = _services.Get<BackgroundTasks>();

        var listed = (await tasks.DescribeAsync(Token)).Single(t => t.Task == BackgroundTaskKind.PhotoDetails);

        Assert.IsTrue(listed.CanStart);
        Assert.IsTrue(listed.CanSchedule);
        Assert.IsFalse(tasks.Cancel(BackgroundTaskKind.PhotoDetails), "Not running.");
        Assert.AreEqual(
            TaskStartResult.Started,
            tasks.Start(BackgroundTaskKind.PhotoDetails, null, TaskTrigger.Manual)
        );
        await _services.Get<PhotoDetailsTask>().Completion;
    }

    [TestMethod]
    public async Task AddsTheColumnsAndIndexesToAnExistingSqliteIndex()
    {
        TestLibrary.RequireSqlite();
        // The index as 2.0 made it, with its files.
        await ScanAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            // The month-and-day column (2.1 too, "on this day") reads TakenAt: it goes first.
            command.CommandText = """
                DROP INDEX "IX_Files_TakenMonthDay_TakenAt";
                ALTER TABLE "Files" DROP COLUMN "TakenMonthDay";
                DROP INDEX "IX_Files_TakenAt";
                DROP INDEX "IX_Files_Extension_DetailsVersion_Id";
                ALTER TABLE "Files" DROP COLUMN "TakenAt";
                ALTER TABLE "Files" DROP COLUMN "TakenAtOffset";
                ALTER TABLE "Files" DROP COLUMN "CameraMake";
                ALTER TABLE "Files" DROP COLUMN "CameraModel";
                ALTER TABLE "Files" DROP COLUMN "Latitude";
                ALTER TABLE "Files" DROP COLUMN "Longitude";
                ALTER TABLE "Files" DROP COLUMN "Iso";
                ALTER TABLE "Files" DROP COLUMN "DetailsVersion";
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);
        await RunAsync(_services.Get<PhotoDetailsTask>(), TaskTrigger.Automatic);

        var tram = await RowAsync("Photos/tram.jpg");
        Assert.AreEqual("Test X100", tram.CameraModel);
        Assert.AreEqual(714, tram.TakenMonthDay, "Computed from the date taken");
        await using var db = await CreateDbAsync();
        Assert.AreEqual(1, await db.Files.CountAsync(f => f.CameraModel == "TEST x100", Token), "Without case.");
        var indexes = await db
            .Database.SqlQuery<string>($"SELECT name AS Value FROM sqlite_master WHERE type = 'index'")
            .ToListAsync(Token);
        CollectionAssert.IsSubsetOf(
            (string[])["IX_Files_TakenAt", "IX_Files_Extension_DetailsVersion_Id", "IX_Files_TakenMonthDay_TakenAt"],
            indexes
        );
    }

    [TestMethod]
    public async Task AddsTheMonthAndDayColumnToAnIndexThatHasTheDatesTaken()
    {
        TestLibrary.RequireSqlite();
        // The index as the first 2.1 builds made it: dates taken read, no month-and-day column ("on this day") yet.
        await ScanAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DROP INDEX "IX_Files_TakenMonthDay_TakenAt";
                ALTER TABLE "Files" DROP COLUMN "TakenMonthDay";
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);

        Assert.AreEqual(714, (await RowAsync("Photos/tram.jpg")).TakenMonthDay, "Filled for the rows already read");
        Assert.AreEqual(102, (await RowAsync("Photos/harbour.jpg")).TakenMonthDay);
        Assert.IsNull((await RowAsync("RFile1.txt")).TakenMonthDay);
    }

    private async Task ScanAsync()
    {
        var progress = new ScanProgress();
        await _services.Get<DirectoryIndexer>().IndexAsync(_library.Root, true, progress, Token);
        Assert.AreEqual(0, progress.Errors);
    }

    private static async Task RunAsync(PhotoDetailsTask task, TaskTrigger trigger)
    {
        Assert.IsTrue(task.TryStart(trigger));
        await task.Completion;
    }

    /// <summary>The rows as an install before 2.1 has them: no details read, no ratings.</summary>
    private async Task ForgetDetailsAsync()
    {
        await using var db = await CreateDbAsync();
        await db.Files.ExecuteUpdateAsync(
            s =>
                s.SetProperty(f => f.TakenAt, (DateTime?)null)
                    .SetProperty(f => f.CameraModel, (string?)null)
                    .SetProperty(f => f.DetailsVersion, (int?)null)
                    .SetProperty(f => f.Rating, (int?)null),
            Token
        );
    }

    private async Task SetRatingAsync(string path, int? stars)
    {
        var fullPath = _library.FullPath(path);
        await using var db = await CreateDbAsync();
        await db
            .Files.Where(f => f.FullName == fullPath)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, stars), Token);
    }

    private async Task<FileEntry> RowAsync(string path)
    {
        var fullPath = _library.FullPath(path);
        await using var db = await CreateDbAsync();
        return await db.Files.AsNoTracking().SingleAsync(f => f.FullName == fullPath, Token);
    }

    private Task<SfeDbContext> CreateDbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
}
