using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// The music tags columns of the index (agents/docs/features/music-tags.md): filled by scans for new and changed audio
/// files, by the "Read music tags" task for files indexed before; and the columns an existing SQLite index gets.
/// </summary>
[TestClass]
public sealed class MusicTagsScanTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        TestSamples.CopyTo("tags.flac", _library.FullPath("Music/Morning Light.flac"));
        TestSamples.CopyTo("tags-id3v23.mp3", _library.FullPath("Music/Second Take.mp3"));
        TestSamples.CopyTo("sine-440hz-2s.wav", _library.FullPath("Music/Untagged.wav"));
        _services = await CoreServices.CreateAsync(_library);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AScanFillsTheColumnsOfNewAudioFiles()
    {
        await ScanAsync();

        var morning = await RowAsync("Music/Morning Light.flac");
        Assert.AreEqual("Morning Light", morning.TrackTitle);
        Assert.AreEqual("The Sample Band", morning.Artist);
        Assert.AreEqual("Various Samples", morning.AlbumArtist);
        Assert.AreEqual("Test Pressings", morning.Album);
        Assert.AreEqual(3, morning.TrackNumber);
        Assert.AreEqual(1, morning.DiscNumber);
        Assert.AreEqual(2004, morning.ReleaseYear);
        Assert.AreEqual("Rock", morning.Genre);
        Assert.AreEqual(MusicTagsReader.Version, morning.MusicTagsVersion);
        Assert.AreEqual("Ωmega Trio", (await RowAsync("Music/Second Take.mp3")).Artist);
        var untagged = await RowAsync("Music/Untagged.wav");
        Assert.AreEqual(MusicTagsReader.Version, untagged.MusicTagsVersion, "Read, nothing found: not read again.");
        Assert.IsNull(untagged.Artist);
        Assert.IsNull((await RowAsync("Media/Holiday 2020.mp4")).MusicTagsVersion, "Not audio: never read.");
    }

    [TestMethod]
    public async Task AChangedFileIsReadAgain()
    {
        await ScanAsync();
        TestSamples.CopyTo("tags.wav", _library.FullPath("Music/Morning Light.flac"));

        await ScanAsync();

        var morning = await RowAsync("Music/Morning Light.flac");
        Assert.AreEqual("Morning Light", morning.TrackTitle);
        Assert.IsNull(morning.AlbumArtist, "The new content has none: emptied.");
        Assert.IsNull(morning.DiscNumber);
    }

    [TestMethod]
    public async Task TheTaskReadsFilesIndexedBefore()
    {
        await ScanAsync();
        await ForgetTagsAsync();
        var task = _services.Get<MusicTagsTask>();

        await RunAsync(task, TaskTrigger.Manual);

        Assert.AreEqual("Test Pressings", (await RowAsync("Music/Morning Light.flac")).Album);
        Assert.AreEqual(1999, (await RowAsync("Music/Second Take.mp3")).ReleaseYear);
        Assert.AreEqual(new MusicTagsStatus(false, 3, 3, task.Status.Started), task.Status);
        var run = (
            await _services.Get<TaskHistory>().ListAsync(BackgroundTaskKind.MusicTags, null, 10, Token)
        ).Runs.Single();
        Assert.AreEqual(TaskOutcome.Completed, run.Outcome);
        Assert.AreEqual("3 of 3 audio files read", run.Summary);
        Assert.IsFalse(await _services.Get<MusicTagsBackfill>().AnyDueAsync(Token));
    }

    [TestMethod]
    public async Task TheTaskPassesFilesItCannotOpenAndTriesThemNextTime()
    {
        await ScanAsync();
        await ForgetTagsAsync();
        File.Delete(_library.FullPath("Music/Second Take.mp3"));

        await RunAsync(_services.Get<MusicTagsTask>(), TaskTrigger.Manual);

        Assert.IsNull((await RowAsync("Music/Second Take.mp3")).MusicTagsVersion);
        Assert.AreEqual(MusicTagsReader.Version, (await RowAsync("Music/Morning Light.flac")).MusicTagsVersion);
        Assert.AreEqual(1, await _services.Get<MusicTagsBackfill>().CountDueAsync(Token));
    }

    [TestMethod]
    public async Task TheTaskResumesWhereItStopped()
    {
        await ScanAsync();
        await ForgetTagsAsync();
        var backfill = _services.Get<MusicTagsBackfill>();

        // A run stopped after its first batch: what it read stays read, the next run reads the rest.
        await foreach (var batch in backfill.BatchesAsync(Token))
        {
            await backfill.ReadAsync([batch[0]], Token);
            break;
        }
        Assert.AreEqual(2, await backfill.CountDueAsync(Token));
        var task = _services.Get<MusicTagsTask>();
        await RunAsync(task, TaskTrigger.Manual);

        Assert.AreEqual(2, task.Status.Total);
        Assert.AreEqual(0, await backfill.CountDueAsync(Token));
    }

    [TestMethod]
    public async Task TheTaskStartsByItselfOnlyWhenFilesAreDue()
    {
        await ScanAsync();
        var task = _services.Get<MusicTagsTask>();

        await task.StartWhenDueAsync(Token);
        await task.Completion;
        Assert.IsNull(task.Status.Started, "Nothing due after a scan: no run.");

        await ForgetTagsAsync();
        await task.StartWhenDueAsync(Token);
        await task.Completion;
        var run = (
            await _services.Get<TaskHistory>().ListAsync(BackgroundTaskKind.MusicTags, null, 10, Token)
        ).Runs.Single();
        Assert.AreEqual(TaskTrigger.Automatic, run.Trigger);
        Assert.AreEqual("Ωmega Trio", (await RowAsync("Music/Second Take.mp3")).Artist);
    }

    [TestMethod]
    public async Task TheTaskIsListedStartedAndCancelledWithTheOthers()
    {
        var tasks = _services.Get<BackgroundTasks>();

        var listed = (await tasks.DescribeAsync(Token)).Single(t => t.Task == BackgroundTaskKind.MusicTags);

        Assert.IsTrue(listed.CanStart);
        Assert.IsTrue(listed.CanSchedule);
        Assert.IsFalse(tasks.Cancel(BackgroundTaskKind.MusicTags), "Not running.");
        Assert.AreEqual(TaskStartResult.Started, tasks.Start(BackgroundTaskKind.MusicTags, null, TaskTrigger.Manual));
        await _services.Get<MusicTagsTask>().Completion;
    }

    [TestMethod]
    public async Task AddsTheColumnsAndIndexesToAnExistingSqliteIndex()
    {
        TestLibrary.RequireSqlite();
        // The index as the first 2.1 builds made it, with its files: no music tags yet.
        await ScanAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DROP INDEX "IX_Files_Artist";
                DROP INDEX "IX_Files_Extension_MusicTagsVersion_Id";
                ALTER TABLE "Files" DROP COLUMN "TrackTitle";
                ALTER TABLE "Files" DROP COLUMN "Artist";
                ALTER TABLE "Files" DROP COLUMN "AlbumArtist";
                ALTER TABLE "Files" DROP COLUMN "Album";
                ALTER TABLE "Files" DROP COLUMN "TrackNumber";
                ALTER TABLE "Files" DROP COLUMN "DiscNumber";
                ALTER TABLE "Files" DROP COLUMN "ReleaseYear";
                ALTER TABLE "Files" DROP COLUMN "Genre";
                ALTER TABLE "Files" DROP COLUMN "MusicTagsVersion";
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);
        await RunAsync(_services.Get<MusicTagsTask>(), TaskTrigger.Automatic);

        Assert.AreEqual("The Sample Band", (await RowAsync("Music/Morning Light.flac")).Artist);
        await using var db = await CreateDbAsync();
        Assert.AreEqual(1, await db.Files.CountAsync(f => f.Artist == "THE sample BAND", Token), "Without case.");
        var indexes = await db
            .Database.SqlQuery<string>($"SELECT name AS Value FROM sqlite_master WHERE type = 'index'")
            .ToListAsync(Token);
        CollectionAssert.IsSubsetOf((string[])["IX_Files_Artist", "IX_Files_Extension_MusicTagsVersion_Id"], indexes);
    }

    private async Task ScanAsync()
    {
        var progress = new ScanProgress();
        await _services.Get<DirectoryIndexer>().IndexAsync(_library.Root, true, progress, Token);
        Assert.AreEqual(0, progress.Errors);
    }

    private static async Task RunAsync(MusicTagsTask task, TaskTrigger trigger)
    {
        Assert.IsTrue(task.TryStart(trigger));
        await task.Completion;
    }

    /// <summary>The rows as an install before music tags has them: none read.</summary>
    private async Task ForgetTagsAsync()
    {
        await using var db = await CreateDbAsync();
        await db.Files.ExecuteUpdateAsync(
            s =>
                s.SetProperty(f => f.Artist, (string?)null)
                    .SetProperty(f => f.Album, (string?)null)
                    .SetProperty(f => f.ReleaseYear, (int?)null)
                    .SetProperty(f => f.MusicTagsVersion, (int?)null),
            Token
        );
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
