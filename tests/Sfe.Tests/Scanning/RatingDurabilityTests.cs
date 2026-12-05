using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// A file's rating lives as long as its tags do (agents/docs/features/favourites-and-ratings.md): through a move found
/// by a scan (missing files and relinks), the trash, and the removal of a duplicate.
/// </summary>
[TestClass]
public sealed class RatingDurabilityTests
{
    private static readonly FileActor Actor = new(7, "tester");

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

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
    public async Task ARatedFileMovedOutsideSfeIsRecordedAsMissingAndGetsItsRatingBack()
    {
        await ScanAsync();
        await RateAsync(4, "Media/photo.jpg");

        Move("Media/photo.jpg", "Albums/beach day.jpg");
        var status = await ScanAsync();

        Assert.AreEqual(1, status.Relinked, "A rated file without tags is followed too");
        Assert.AreEqual(4, await RatingAsync("Albums/beach day.jpg"));
        Assert.AreEqual(0, await _services.Get<RelinkService>().CountAsync(Token));
    }

    [TestMethod]
    public async Task AMissingFileKeepsItsRatingUntilItIsRelinkedByHand()
    {
        await ScanAsync();
        await RateAsync(3, "Media/photo.jpg");
        await RateAsync(5, "RFile1.txt");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        await using (var db = await DbAsync())
            Assert.AreEqual(3, (await db.MissingFiles.SingleAsync(Token)).Rating);
        var missing = Assert.ContainsSingle((await _services.Get<RelinkService>().ListAsync(null, null, Token)).Items);

        var relinked = await _services.Get<RelinkService>().RelinkAsync(missing.Id, "RFile2", Token);

        Assert.AreEqual(RelinkStatus.Relinked, relinked);
        Assert.AreEqual(3, await RatingAsync("RFile2"));
    }

    [TestMethod]
    public async Task ATrashedFolderGivesItsFilesTheirRatingsBack()
    {
        await ScanAsync();
        await RateAsync(2, "ChildDir/AFile1.txt");
        await RateAsync(5, "ChildDir/AFile2");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("ChildDir", permanent: false, Actor, Token);
        Assert.AreEqual(FileOperationStatus.Done, deleted.Status, deleted.Message);
        await using (var db = await DbAsync())
            Assert.AreEqual(0, await db.MissingFiles.CountAsync(Token), "Deleted, not missing");
        var restored = await _services.Get<TrashRestorer>().RestoreAsync(deleted.TrashId!.Value, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, restored.Status, restored.Message);
        Assert.AreEqual(2, await RatingAsync("ChildDir/AFile1.txt"));
        Assert.AreEqual(5, await RatingAsync("ChildDir/AFile2"));
    }

    [TestMethod]
    public async Task ATrashedFileGivesItsRatingBack()
    {
        await ScanAsync();
        await RateAsync(1, "RFile1.txt");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("RFile1.txt", permanent: false, Actor, Token);
        var restored = await _services.Get<TrashRestorer>().RestoreAsync(deleted.TrashId!.Value, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, restored.Status, restored.Message);
        Assert.AreEqual(1, await RatingAsync("RFile1.txt"));
    }

    [TestMethod]
    public async Task TheKeptCopyOfADuplicateTakesTheRemovedOnesRatingOnlyWhenItHasNone()
    {
        Copy("Media/photo.jpg", "Copies/photo (1).jpg");
        Copy("Media/photo.jpg", "Copies/photo (2).jpg");
        await ScanAsync();
        await RateAsync(4, "Copies/photo (1).jpg");
        await RateAsync(2, "Copies/photo (2).jpg");
        var remover = _services.Get<DuplicateRemover>();

        var first = await remover.RemoveAsync("Copies/photo (1).jpg", "Media/photo.jpg", Actor, Token);
        var second = await remover.RemoveAsync("Copies/photo (2).jpg", "Media/photo.jpg", Actor, Token);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, first.Status, first.Error);
        Assert.AreEqual(DuplicateRemovalStatus.Removed, second.Status, second.Error);
        Assert.AreEqual(4, await RatingAsync("Media/photo.jpg"), "Its own rating, once it has one, stays");
    }

    /// <summary>Scans the whole library the way the Scan button does, relinking pass included.</summary>
    private async Task<ScanStatus> ScanAsync()
    {
        var coordinator = _services.Get<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
        var status = coordinator.Status;
        Assert.AreEqual(ScanState.Completed, status.State, status.Message);
        return status;
    }

    private async Task RateAsync(int stars, string path)
    {
        var result = await _services.Get<RatingService>().SetAsync(new RatingChange([path], stars), Token);
        Assert.IsNotNull(result.Files, string.Join(" ", result.Errors?.SelectMany(e => e.Value) ?? []));
    }

    private async Task<int?> RatingAsync(string path)
    {
        await using var db = await DbAsync();
        var fullName = _library.FullPath(path);
        return await db.Files.Where(f => f.FullName == fullName).Select(f => f.Rating).SingleAsync(Token);
    }

    private Task<SfeDbContext> DbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);

    private void Copy(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_library.FullPath(to))!);
        File.Copy(_library.FullPath(from), _library.FullPath(to));
    }

    private void Move(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_library.FullPath(to))!);
        File.Move(_library.FullPath(from), _library.FullPath(to));
    }
}
