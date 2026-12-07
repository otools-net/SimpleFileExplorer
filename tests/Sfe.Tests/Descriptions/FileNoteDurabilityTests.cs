using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Descriptions;

/// <summary>
/// A file's description lives as long as its tags do (agents/docs/features/descriptions.md): through renames in SFE,
/// a move found by a scan (missing files and relinks), the trash, and the removal of a duplicate; it goes with a file
/// deleted for good.
/// </summary>
[TestClass]
public sealed class FileNoteDurabilityTests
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
    public async Task ADescribedFileMovedOutsideSfeIsRecordedAsMissingAndGetsItsDescriptionBack()
    {
        await ScanAsync();
        await DescribeAsync("Media/photo.jpg", "The beach");

        Move("Media/photo.jpg", "Albums/beach day.jpg");
        var status = await ScanAsync();

        Assert.AreEqual(1, status.Relinked, "A described file without tags is followed too");
        Assert.AreEqual("The beach", await TextAsync("Albums/beach day.jpg"));
        Assert.AreEqual(0, await _services.Get<RelinkService>().CountAsync(Token));
    }

    [TestMethod]
    public async Task AMissingFileKeepsItsDescriptionUntilItIsRelinkedByHand()
    {
        await ScanAsync();
        await DescribeAsync("Media/photo.jpg", "The beach");
        await DescribeAsync("RFile2", "Its own");
        await DescribeAsync("RFile1.txt", "Another");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        await using (var db = await DbAsync())
            Assert.AreEqual("The beach", (await db.MissingFileNotes.SingleAsync(Token)).Text);
        var missing = Assert.ContainsSingle((await _services.Get<RelinkService>().ListAsync(null, null, Token)).Items);

        var relinked = await _services.Get<RelinkService>().RelinkAsync(missing.Id, "RFile2", Token);

        Assert.AreEqual(RelinkStatus.Relinked, relinked);
        Assert.AreEqual("Its own", await TextAsync("RFile2"), "A description written on the target stays");
        await using (var db = await DbAsync())
            Assert.AreEqual(0, await db.MissingFileNotes.CountAsync(Token), "Gone with the missing file");
    }

    [TestMethod]
    public async Task ARelinkGivesTheDescriptionToAFileWithout()
    {
        await ScanAsync();
        await DescribeAsync("Media/photo.jpg", "The beach");
        File.Delete(_library.FullPath("Media/photo.jpg"));
        await ScanAsync();
        var missing = Assert.ContainsSingle((await _services.Get<RelinkService>().ListAsync(null, null, Token)).Items);

        await _services.Get<RelinkService>().RelinkAsync(missing.Id, "RFile2", Token);

        Assert.AreEqual("The beach", await TextAsync("RFile2"));
    }

    [TestMethod]
    public async Task ARenameInSfeKeepsTheDescription()
    {
        await ScanAsync();
        await DescribeAsync("RFile1.txt", "Minutes");

        var renamed = await _services.Get<FileRenames>().RenameAsync("RFile1.txt", "Minutes.txt", Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, renamed.Status, renamed.Message);
        Assert.AreEqual("Minutes", await TextAsync("Minutes.txt"));
    }

    [TestMethod]
    public async Task ATrashedFolderGivesItsFilesTheirDescriptionsBack()
    {
        await ScanAsync();
        await DescribeAsync("ChildDir/AFile1.txt", "First");
        await DescribeAsync("ChildDir/AFile2", "Second");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("ChildDir", permanent: false, Actor, Token);
        Assert.AreEqual(FileOperationStatus.Done, deleted.Status, deleted.Message);
        await using (var db = await DbAsync())
        {
            Assert.AreEqual(0, await db.FileNotes.CountAsync(Token), "The rows went with the files");
            Assert.AreEqual(2, await db.TrashNotes.CountAsync(Token));
        }
        var restored = await _services.Get<TrashRestorer>().RestoreAsync(deleted.TrashId!.Value, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, restored.Status, restored.Message);
        Assert.AreEqual("First", await TextAsync("ChildDir/AFile1.txt"));
        Assert.AreEqual("Second", await TextAsync("ChildDir/AFile2"));
    }

    [TestMethod]
    public async Task AFileDeletedForGoodTakesItsDescriptionWithIt()
    {
        await ScanAsync();
        await DescribeAsync("RFile1.txt", "Gone soon");

        var deleted = await _services.Get<FileDeletes>().DeleteAsync("RFile1.txt", permanent: true, Actor, Token);

        Assert.AreEqual(FileOperationStatus.Done, deleted.Status, deleted.Message);
        await using var db = await DbAsync();
        Assert.AreEqual(0, await db.FileNotes.CountAsync(Token));
        Assert.AreEqual(0, await db.MissingFileNotes.CountAsync(Token));
    }

    [TestMethod]
    public async Task TheKeptCopyOfADuplicateTakesTheRemovedOnesDescriptionOnlyWhenItHasNone()
    {
        Copy("Media/photo.jpg", "Copies/photo (1).jpg");
        Copy("Media/photo.jpg", "Copies/photo (2).jpg");
        await ScanAsync();
        await DescribeAsync("Copies/photo (1).jpg", "First copy");
        await DescribeAsync("Copies/photo (2).jpg", "Second copy");
        var remover = _services.Get<DuplicateRemover>();

        var first = await remover.RemoveAsync("Copies/photo (1).jpg", "Media/photo.jpg", Actor, Token);
        var second = await remover.RemoveAsync("Copies/photo (2).jpg", "Media/photo.jpg", Actor, Token);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, first.Status, first.Error);
        Assert.AreEqual(DuplicateRemovalStatus.Removed, second.Status, second.Error);
        Assert.AreEqual("First copy", await TextAsync("Media/photo.jpg"), "Its own description, once it has one");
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

    private async Task DescribeAsync(string path, string text)
    {
        var result = await _services.Get<FileNoteService>().SetAsync(path, text, 1, Token);
        Assert.IsNotNull(result.FullPath, string.Join(" ", result.Errors?.SelectMany(e => e.Value) ?? []));
    }

    private async Task<string?> TextAsync(string path) =>
        (await _services.Get<FileNoteService>().GetAsync(_library.FullPath(path), Token))?.Text;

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
