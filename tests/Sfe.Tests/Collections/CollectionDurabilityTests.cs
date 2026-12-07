using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Collections;

/// <summary>
/// A collection's items follow the index's file rows (agents/docs/features/collections.md): through renames, through
/// a move found by a scan (missing files and relinks) and the removal of a duplicate; a deleted file leaves its
/// collections, and an account's collections go with it. Also the order, and the caps.
/// </summary>
[TestClass]
public sealed class CollectionDurabilityTests
{
    private const int Alice = 41;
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
    public async Task ItemsKeepTheirOrderAndABlockMovesWithoutRenumberingTheRest()
    {
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt", "RFile2", "Media/photo.jpg", "ChildDir/AFile1.txt");
        var before = await PositionsAsync(id);

        var moved = await Writer.MoveAsync(
            id,
            [await FileIdAsync("ChildDir/AFile1.txt"), await FileIdAsync("RFile2")],
            await FileIdAsync("RFile1.txt"),
            Token
        );

        Assert.AreEqual(CollectionChange.Done, moved);
        CollectionAssert.AreEqual(
            new[] { "RFile2", "ChildDir/AFile1.txt", "RFile1.txt", "Media/photo.jpg" },
            await OrderAsync(id),
            "The block keeps its own order"
        );
        var after = await PositionsAsync(id);
        Assert.AreEqual(before["RFile1.txt"], after["RFile1.txt"], "The others keep their places");
        Assert.AreEqual(before["Media/photo.jpg"], after["Media/photo.jpg"]);
    }

    [TestMethod]
    public async Task ARenamedFileStaysInItsCollectionAndADeletedOneLeavesIt()
    {
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt", "Media/photo.jpg");

        var renamed = await _services.Get<FileRenames>().RenameAsync("Media/photo.jpg", "beach.jpg", Actor, Token);
        var deleted = await _services.Get<FileDeletes>().DeleteAsync("RFile1.txt", permanent: false, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, renamed.Status, renamed.Message);
        Assert.AreEqual(FileOperationStatus.Done, deleted.Status, deleted.Message);
        CollectionAssert.AreEqual(new[] { "Media/beach.jpg" }, await OrderAsync(id));
    }

    [TestMethod]
    public async Task AFileMovedOutsideSfeGoesBackToItsPlaceWhenRelinked()
    {
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt", "Media/photo.jpg", "RFile2");

        Move("Media/photo.jpg", "Albums/beach day.jpg");
        var status = await ScanAsync();

        Assert.AreEqual(1, status.Relinked, "A file in a collection, without tags, is followed too");
        CollectionAssert.AreEqual(new[] { "RFile1.txt", "Albums/beach day.jpg", "RFile2" }, await OrderAsync(id));
        await using var db = await DbAsync();
        Assert.AreEqual(0, await db.MissingFileCollectionItems.CountAsync(Token), "Forgotten with the missing file");
    }

    [TestMethod]
    public async Task AMissingFileIsKeptOutOfTheCollectionUntilItIsRelinkedOrForgotten()
    {
        await ScanAsync();
        var id = await CollectionAsync("Media/photo.jpg", "RFile1.txt");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await OrderAsync(id), "Not shown while missing");
        var relinks = _services.Get<RelinkService>();
        var missing = Assert.ContainsSingle((await relinks.ListAsync(null, null, Token)).Items);

        var relinked = await relinks.RelinkAsync(missing.Id, "RFile2", Token);

        Assert.AreEqual(RelinkStatus.Relinked, relinked);
        CollectionAssert.AreEqual(
            new[] { "RFile2", "RFile1.txt" },
            await OrderAsync(id),
            "At the missing file's place"
        );
    }

    [TestMethod]
    public async Task TheKeptCopyOfADuplicateTakesThePlaceOfTheRemovedOne()
    {
        Copy("Media/photo.jpg", "Copies/photo (1).jpg");
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt", "Copies/photo (1).jpg");

        var removal = await _services
            .Get<DuplicateRemover>()
            .RemoveAsync("Copies/photo (1).jpg", "Media/photo.jpg", Actor, Token);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, removal.Status, removal.Error);
        CollectionAssert.AreEqual(new[] { "RFile1.txt", "Media/photo.jpg" }, await OrderAsync(id));
    }

    [TestMethod]
    public async Task ADeletedAccountsCollectionsAreDeleted()
    {
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt");
        var cleanup = _services.Get<FavouriteCleanup>();
        CollectionAssert.Contains((await cleanup.AccountsAsync(Token)).ToList(), Alice);

        await cleanup.RemoveAccountAsync(Alice, Token);

        Assert.IsNull(await Store.GetAsync(id, Token));
        await using var db = await DbAsync();
        Assert.AreEqual(0, await db.CollectionItems.CountAsync(Token), "The items go with it");
        Assert.AreEqual(1, await db.Files.CountAsync(f => f.FullName == _library.FullPath("RFile1.txt"), Token));
    }

    [TestMethod]
    public async Task ACollectionHoldsAtMostItsCapAndAnAccountAtMostItsCollections()
    {
        await ScanAsync();
        var id = await CollectionAsync("RFile1.txt");
        await using (var db = await DbAsync())
        {
            var folder = await db.Directories.Select(d => d.Id).FirstAsync(Token);
            var files = Enumerable
                .Range(0, CollectionLimits.MaxItems - 1)
                .Select(i => new FileEntry
                {
                    FullName = _library.FullPath($"Fake/f{i}.txt"),
                    Name = $"f{i}",
                    Extension = ".txt",
                    DirectoryId = folder,
                })
                .ToList();
            db.Files.AddRange(files);
            await db.SaveChangesAsync(Token);
            await Writer.AddAsync(id, [.. files.Select(f => f.Id)], null, Token);
            db.Collections.AddRange(
                Enumerable
                    .Range(0, CollectionLimits.MaxPerAccount - 1)
                    .Select(i => new Collection { Name = $"c{i}", OwnerId = Alice })
            );
            await db.SaveChangesAsync(Token);
        }

        var full = await Writer.AddAsync(id, [await FileIdAsync("RFile2")], null, Token);
        var again = await Writer.AddAsync(id, [await FileIdAsync("RFile1.txt")], null, Token);
        var tooMany = await Store.CreateAsync(Alice, "One more", false, Token);

        Assert.AreEqual(CollectionChange.Full, full.Status);
        Assert.AreEqual(new CollectionAddition(CollectionChange.Done), again, "A file already there is no addition");
        Assert.IsNull(tooMany);
    }

    private CollectionStore Store => _services.Get<CollectionStore>();

    private CollectionItemWriter Writer => _services.Get<CollectionItemWriter>();

    /// <summary>Alice's new collection holding <paramref name="paths"/>, in that order.</summary>
    private async Task<int> CollectionAsync(params string[] paths)
    {
        var collection = await Store.CreateAsync(Alice, "Holidays", false, Token);
        var (ids, errors) = await Writer.IndexAsync(paths, Token);
        Assert.IsNotNull(ids, string.Join(" ", errors?.SelectMany(e => e.Value) ?? []));
        var added = await Writer.AddAsync(collection!.Id, ids, null, Token);
        Assert.AreEqual(paths.Length, added.Added);
        return collection.Id;
    }

    private async Task<string[]> OrderAsync(int id)
    {
        var page = await _services.Get<CollectionReader>().PageAsync(id, null, null, 100, Token);
        return [.. page!.Items.Select(i => i.Path)];
    }

    private async Task<Dictionary<string, long>> PositionsAsync(int id)
    {
        await using var db = await DbAsync();
        var rows = await db
            .CollectionItems.Where(i => i.CollectionId == id)
            .Select(i => new { i.File!.FullName, i.Position })
            .ToListAsync(Token);
        return rows.ToDictionary(
            r => Path.GetRelativePath(_library.Root, r.FullName).Replace('\\', '/'),
            r => r.Position
        );
    }

    private async Task<int> FileIdAsync(string path)
    {
        await using var db = await DbAsync();
        var fullName = _library.FullPath(path);
        return await db.Files.Where(f => f.FullName == fullName).Select(f => f.Id).SingleAsync(Token);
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
