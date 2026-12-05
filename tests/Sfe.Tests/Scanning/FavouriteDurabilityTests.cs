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
/// Each account's favourites live as long as tags do (agents/docs/features/favourites-and-ratings.md): through a move
/// found by a scan (missing files and relinks), the trash, and the removal of a duplicate; and they go with the
/// account (<see cref="FavouriteCleanup"/>).
/// </summary>
[TestClass]
public sealed class FavouriteDurabilityTests
{
    private const int Alice = 41;
    private const int Bob = 42;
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
    public async Task AFavouriteMovedOutsideSfeIsRecordedAsMissingAndGetsItsFavouritesBack()
    {
        await ScanAsync();
        await FavouriteAsync(Alice, "Media/photo.jpg");
        await FavouriteAsync(Bob, "Media/photo.jpg");

        Move("Media/photo.jpg", "Albums/beach day.jpg");
        var status = await ScanAsync();

        Assert.AreEqual(1, status.Relinked, "A favourite without tags or rating is followed too");
        CollectionAssert.AreEquivalent(new[] { Alice, Bob }, await FavouritesOfAsync("Albums/beach day.jpg"));
        await using var db = await DbAsync();
        Assert.AreEqual(0, await db.MissingFileFavourites.CountAsync(Token), "Forgotten with the missing file");
    }

    [TestMethod]
    public async Task AMissingFileKeepsItsFavouritesUntilItIsRelinkedByHand()
    {
        await ScanAsync();
        await FavouriteAsync(Alice, "Media/photo.jpg");
        await FavouriteAsync(Bob, "RFile2");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        await using (var db = await DbAsync())
            Assert.AreEqual(Alice, (await db.MissingFileFavourites.SingleAsync(Token)).UserId);
        var missing = Assert.ContainsSingle((await _services.Get<RelinkService>().ListAsync(null, null, Token)).Items);

        var relinked = await _services.Get<RelinkService>().RelinkAsync(missing.Id, "RFile2", Token);

        Assert.AreEqual(RelinkStatus.Relinked, relinked);
        CollectionAssert.AreEquivalent(new[] { Alice, Bob }, await FavouritesOfAsync("RFile2"), "Joined, not replaced");
    }

    [TestMethod]
    public async Task ATrashedFolderGivesItsFilesTheirFavouritesBack()
    {
        await ScanAsync();
        await FavouriteAsync(Alice, "ChildDir/AFile1.txt");
        await FavouriteAsync(Bob, "ChildDir/AFile1.txt");
        await FavouriteAsync(Bob, "ChildDir/AFile2");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("ChildDir", permanent: false, Actor, Token);
        Assert.AreEqual(FileOperationStatus.Done, deleted.Status, deleted.Message);
        await using (var db = await DbAsync())
        {
            Assert.AreEqual(0, await db.MissingFiles.CountAsync(Token), "Deleted, not missing");
            Assert.AreEqual(0, await db.FileMarks.CountAsync(Token));
        }
        var restored = await _services.Get<TrashRestorer>().RestoreAsync(deleted.TrashId!.Value, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, restored.Status, restored.Message);
        CollectionAssert.AreEquivalent(new[] { Alice, Bob }, await FavouritesOfAsync("ChildDir/AFile1.txt"));
        CollectionAssert.AreEquivalent(new[] { Bob }, await FavouritesOfAsync("ChildDir/AFile2"));
        await using (var db = await DbAsync())
            Assert.AreEqual(0, await db.TrashFavourites.CountAsync(Token), "Gone with the entry");
    }

    [TestMethod]
    public async Task ATrashedFileGivesItsFavouritesBack()
    {
        await ScanAsync();
        await FavouriteAsync(Alice, "RFile1.txt");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("RFile1.txt", permanent: false, Actor, Token);
        var restored = await _services.Get<TrashRestorer>().RestoreAsync(deleted.TrashId!.Value, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, restored.Status, restored.Message);
        CollectionAssert.AreEquivalent(new[] { Alice }, await FavouritesOfAsync("RFile1.txt"));
    }

    [TestMethod]
    public async Task TheKeptCopyOfADuplicateTakesTheFavouritesOfTheRemovedOnes()
    {
        Copy("Media/photo.jpg", "Copies/photo (1).jpg");
        await ScanAsync();
        await FavouriteAsync(Alice, "Media/photo.jpg");
        await FavouriteAsync(Alice, "Copies/photo (1).jpg");
        await FavouriteAsync(Bob, "Copies/photo (1).jpg");

        var removal = await _services
            .Get<DuplicateRemover>()
            .RemoveAsync("Copies/photo (1).jpg", "Media/photo.jpg", Actor, Token);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, removal.Status, removal.Error);
        CollectionAssert.AreEquivalent(new[] { Alice, Bob }, await FavouritesOfAsync("Media/photo.jpg"));
        await using var db = await DbAsync();
        Assert.AreEqual(2, await db.TrashFavourites.CountAsync(Token), "The removed copy keeps its own for a restore");
    }

    [TestMethod]
    public async Task ADeletedAccountsFavouritesLeaveTheFilesTheMissingFilesAndTheTrash()
    {
        await ScanAsync();
        await FavouriteAsync(Alice, "RFile1.txt");
        await FavouriteAsync(Bob, "RFile1.txt");
        await FavouriteAsync(Alice, "Media/photo.jpg");
        await FavouriteAsync(Alice, "RFile2");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        await _services.Get<FileDeletes>().DeleteAsync("RFile2", permanent: false, Actor, Token);
        var cleanup = _services.Get<FavouriteCleanup>();
        CollectionAssert.AreEquivalent(new[] { Alice, Bob }, (await cleanup.AccountsAsync(Token)).ToArray());

        var removed = await cleanup.RemoveAccountAsync(Alice, Token);

        Assert.AreEqual(3, removed);
        CollectionAssert.AreEquivalent(new[] { Bob }, (await cleanup.AccountsAsync(Token)).ToArray());
        CollectionAssert.AreEquivalent(new[] { Bob }, await FavouritesOfAsync("RFile1.txt"));
        await using var db = await DbAsync();
        Assert.AreEqual(1, await db.MissingFiles.CountAsync(Token), "The missing file stays, without the favourite");
    }

    [TestMethod]
    public async Task AnAccountWithMoreFavouritesThanABatchLosesThemAll()
    {
        var names = Enumerable.Range(0, FavouriteCleanup.BatchSize + 5).Select(i => $"Many/f{i}.txt").ToList();
        foreach (var name in names)
            _library.AddFile(name, 1);
        await ScanAsync();
        await using (var db = await DbAsync())
        {
            var ids = await db.Files.Select(f => f.Id).ToListAsync(Token);
            db.FileMarks.AddRange(ids.Select(id => new FileMark { FileId = id, UserId = Alice }));
            await db.SaveChangesAsync(Token);
        }

        var removed = await _services.Get<FavouriteCleanup>().RemoveAccountAsync(Alice, Token);

        Assert.IsGreaterThan(FavouriteCleanup.BatchSize, removed);
        await using (var db = await DbAsync())
            Assert.AreEqual(0, await db.FileMarks.CountAsync(Token));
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

    private async Task FavouriteAsync(int userId, string path)
    {
        var change = new FavouriteChange([path], true);
        var result = await _services.Get<FavouriteService>().SetAsync(userId, change, Token);
        Assert.IsNotNull(result.Files, string.Join(" ", result.Errors?.SelectMany(e => e.Value) ?? []));
    }

    private async Task<int[]> FavouritesOfAsync(string path)
    {
        await using var db = await DbAsync();
        var fullName = _library.FullPath(path);
        return await db.FileMarks.Where(m => m.File!.FullName == fullName).Select(m => m.UserId).ToArrayAsync(Token);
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
