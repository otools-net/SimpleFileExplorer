using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Duplicates;

/// <summary>
/// Similar pictures from end to end (thumbnail, hash, index, comparison) with a real ffmpeg, on the committed
/// near-duplicates of <c>tests/samples/media/</c>: set <c>SFE_TEST_FFMPEG</c> to its path, or put it on PATH.
/// Inconclusive without it.
/// </summary>
[TestClass]
public sealed class SimilarPictureTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    private PictureHashTask Hashes => _services.Get<PictureHashTask>();

    private SimilarPictureFinder Finder => _services.Get<SimilarPictureFinder>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        TestSamples.CopyTo("mandelbrot-640x480.jpg", _library.FullPath("Photos/zoom.jpg"));
        TestSamples.CopyTo("mandelbrot-320x240.jpg", _library.FullPath("Photos/Small/zoom small.jpg"));
        TestSamples.CopyTo("mandelbrot-640x480-low.jpg", _library.FullPath("Photos/zoom low.jpg"));
        TestSamples.CopyTo("mandelbrot-cropped.jpg", _library.FullPath("Photos/zoom cropped.jpg"));
        TestSamples.CopyTo("testsrc2-640x480.jpg", _library.FullPath("Photos/pattern.jpg"));
        TestSamples.CopyTo("grey-64x48.jpg", _library.FullPath("Photos/grey.jpg"));
        _services = await CoreServices.CreateAsync(_library, s =>
        {
            s["Sfe:Thumbnails:FfmpegPath"] = Environment.GetEnvironmentVariable("SFE_TEST_FFMPEG")
                is { Length: > 0 } path
                ? path
                : "ffmpeg";
            s["Sfe:FileTracking:Duplicates:AllowRemove"] = "true";
        });
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the similar picture tests.");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task CopiesHashCloseAndOtherPicturesFar()
    {
        await ScanAsync();
        await HashAsync();

        var zoom = await HashOfAsync("Photos/zoom.jpg");
        Assert.IsLessThanOrEqualTo(4, PictureHash.Distance(zoom, await HashOfAsync("Photos/Small/zoom small.jpg")));
        Assert.IsLessThanOrEqualTo(2, PictureHash.Distance(zoom, await HashOfAsync("Photos/zoom low.jpg")));
        Assert.IsLessThanOrEqualTo(6, PictureHash.Distance(zoom, await HashOfAsync("Photos/zoom cropped.jpg")));
        Assert.IsGreaterThanOrEqualTo(20, PictureHash.Distance(zoom, await HashOfAsync("Photos/pattern.jpg")));
        var grey = await RowAsync("Photos/grey.jpg");
        Assert.IsNull(grey.PictureHash, "Flat: no hash.");
        Assert.AreEqual(PictureHash.Version, grey.PictureHashVersion, "Hashed, with nothing: not tried again.");
        Assert.IsNull((await RowAsync("RFile1.txt")).PictureHashVersion, "Not a picture: never hashed.");
    }

    [TestMethod]
    public async Task AThumbnailHashesTheSameAloneOrInABatchWithADamagedOne()
    {
        await ScanAsync();
        var thumbnails = _services.Get<ThumbnailService>();
        var zoom = (await thumbnails.GetAsync("Photos/zoom.jpg", Token))!;
        var pattern = (await thumbnails.GetAsync("Photos/pattern.jpg", Token))!;
        var damaged = Path.Combine(_library.Root, "damaged.jpg");
        await File.WriteAllBytesAsync(damaged, [0xFF, 0xD8, 0xFF, 0xDB, 1, 2, 3, 0xFF, 0xD9], Token);
        var reader = _services.Get<PictureHashReader>();

        var alone = await reader.HashAsync([zoom], Token);
        var again = await reader.HashAsync([zoom], Token);
        var batch = await reader.HashAsync([zoom, damaged, pattern, zoom], Token);

        Assert.IsNotNull(alone[0]);
        Assert.AreEqual(alone[0], again[0], "The same thumbnail, the same hash.");
        Assert.AreEqual(alone[0], batch[0]);
        Assert.IsNull(batch[1]);
        Assert.AreEqual((await reader.HashAsync([pattern], Token))[0], batch[2]);
        Assert.AreEqual(alone[0], batch[3]);
    }

    [TestMethod]
    public async Task TheCopiesAreGroupedWithTheBiggestPictureFirst()
    {
        await ScanAsync();
        await HashAsync();

        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;
        var results = (await Finder.FindAsync("", null, null, Token))!;

        Assert.AreEqual(SimilarVideoState.Completed, results.Status.State, results.Status.Message);
        Assert.IsTrue(results.ThumbnailsAvailable);
        var summary = results.Summary!;
        Assert.AreEqual(0, summary.Waiting);
        Assert.AreEqual(90, summary.MinimumPercent);
        var group = Assert.ContainsSingle(results.Groups);
        Assert.AreEqual(4, group.Count);
        Assert.AreEqual("Photos/zoom.jpg", group.Pictures[0].File.Path, "640×480 and the biggest file");
        Assert.IsNull(group.Pictures[0].Match);
        Assert.AreEqual(640, group.Pictures[0].Width);
        CollectionAssert.AreEquivalent(
            new[] { "Photos/Small/zoom small.jpg", "Photos/zoom low.jpg", "Photos/zoom cropped.jpg" },
            group.Pictures.Skip(1).Select(p => p.File.Path).ToArray()
        );
        Assert.IsTrue(group.Pictures.Skip(1).All(p => p.Match >= 90));
        // What all but the biggest file take (the cropped copy is bigger than the reference).
        var sizes = group.Pictures.Select(p => p.File.Size).ToList();
        Assert.AreEqual(sizes.Sum() - sizes.Max(), group.WastedBytes);

        var small = (await Finder.FindAsync("Photos/Small", null, null, Token))!;
        Assert.AreEqual(4, Assert.ContainsSingle(small.Groups).Count, "A group with a picture in the folder.");
    }

    [TestMethod]
    public async Task ASimilarPictureIsRemovedForTheOneKeptOnlyWhenTheyAreGrouped()
    {
        await ScanAsync();
        await HashAsync();
        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;
        var removed = _library.FullPath("Photos/zoom low.jpg");

        Assert.IsTrue(Finder.AreGrouped(removed, _library.FullPath("Photos/zoom.jpg")));
        Assert.IsFalse(Finder.AreGrouped(removed, _library.FullPath("Photos/pattern.jpg")));
        var result = await _services
            .Get<DuplicateRemover>()
            .RemoveSimilarAsync("Photos/zoom low.jpg", "Photos/zoom.jpg", new FileActor(null, "tests"), Token);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, result.Status, result.Error);
        Assert.IsFalse(File.Exists(removed));
        Assert.IsNotNull(result.TrashId);
    }

    [TestMethod]
    public async Task AChangedPictureIsHashedAgainAndTheTaskResumesWhereItWas()
    {
        await ScanAsync();
        await HashAsync();
        var backfill = _services.Get<PictureHashBackfill>();
        Assert.IsFalse(await backfill.AnyDueAsync(Token), "Every picture hashed.");
        var before = await HashOfAsync("Photos/zoom low.jpg");

        TestSamples.CopyTo("testsrc2-640x480.jpg", _library.FullPath("Photos/zoom low.jpg"));
        File.SetLastWriteTimeUtc(_library.FullPath("Photos/zoom low.jpg"), DateTime.UtcNow.AddMinutes(1));
        await ScanAsync();

        Assert.IsNull((await RowAsync("Photos/zoom low.jpg")).PictureHashVersion, "Changed: due again.");
        Assert.AreEqual(1, await backfill.CountDueAsync(Token), "Only the changed picture.");
        await Hashes.StartWhenDueAsync(Token);
        await Hashes.Completion;
        Assert.AreEqual(1, Hashes.Status.Total);
        var after = await HashOfAsync("Photos/zoom low.jpg");
        Assert.AreNotEqual(before, after);
        Assert.AreEqual(await HashOfAsync("Photos/pattern.jpg"), after);
    }

    [TestMethod]
    public async Task TheTasksAreListedStartedAndCancelledWithTheOthers()
    {
        await ScanAsync();
        var tasks = _services.Get<BackgroundTasks>();

        var listed = await tasks.DescribeAsync(Token);

        Assert.IsTrue(listed.Single(t => t.Task == BackgroundTaskKind.PictureHashes).CanStart);
        Assert.IsTrue(listed.Single(t => t.Task == BackgroundTaskKind.SimilarPictures).CanSchedule);
        Assert.AreEqual(
            TaskStartResult.Started,
            tasks.Start(BackgroundTaskKind.PictureHashes, null, TaskTrigger.Manual)
        );
        await Hashes.Completion;
        var run = (
            await _services.Get<TaskHistory>().ListAsync(BackgroundTaskKind.PictureHashes, null, 10, Token)
        ).Runs.Single();
        Assert.AreEqual(TaskOutcome.Completed, run.Outcome);
        Assert.AreEqual(Hashes.Status.Hashed, Hashes.Status.Total);
        Assert.AreEqual(
            TaskStartResult.Started,
            tasks.Start(BackgroundTaskKind.SimilarPictures, null, TaskTrigger.Manual)
        );
        await Finder.Completion;
    }

    [TestMethod]
    public async Task AddsTheColumnsAndIndexesToAnExistingSqliteIndexThenHashesEveryPicture()
    {
        TestLibrary.RequireSqlite();
        // The index as 2.0 made it, with its files.
        await ScanAsync();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DROP INDEX "IX_Files_Extension_PictureHashVersion_Id";
                DROP INDEX "IX_Files_PictureHash_Id";
                ALTER TABLE "Files" DROP COLUMN "PictureHash";
                ALTER TABLE "Files" DROP COLUMN "PictureHashVersion";
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);
        Assert.IsTrue(await _services.Get<PictureHashBackfill>().AnyDueAsync(Token), "Every picture is due.");
        await Hashes.StartWhenDueAsync(Token);
        await Hashes.Completion;

        Assert.IsNotNull((await RowAsync("Photos/zoom.jpg")).PictureHash);
        await using var db = await _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
        var indexes = await db
            .Database.SqlQuery<string>($"SELECT name AS Value FROM sqlite_master WHERE type = 'index'")
            .ToListAsync(Token);
        CollectionAssert.IsSubsetOf(
            (string[])["IX_Files_Extension_PictureHashVersion_Id", "IX_Files_PictureHash_Id"],
            indexes
        );
    }

    private async Task ScanAsync()
    {
        var scan = _services.Get<ScanCoordinator>();
        Assert.IsTrue(scan.TryStart(""));
        await scan.Completion!;
    }

    private async Task HashAsync()
    {
        Assert.IsTrue(Hashes.TryStart());
        await Hashes.Completion;
    }

    private async Task<FileEntry> RowAsync(string relativePath)
    {
        var fullPath = _library.FullPath(relativePath);
        await using var db = await _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
        return await db.Files.AsNoTracking().SingleAsync(f => f.FullName == fullPath, Token);
    }

    private async Task<long> HashOfAsync(string relativePath) =>
        (await RowAsync(relativePath)).PictureHash ?? throw new AssertFailedException($"{relativePath}: no hash");
}
