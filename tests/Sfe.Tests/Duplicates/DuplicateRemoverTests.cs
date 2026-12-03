using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Scanning;

namespace Otools.Net.Sfe.Tests.Duplicates;

/// <summary>
/// The answers of <see cref="DuplicateRemover.RemoveAsync"/> when it refuses, word for word, in the order it checks
/// (<see cref="FileTrackingTests"/> has the removals).
/// </summary>
[TestClass]
public sealed class DuplicateRemoverTests
{
    private static readonly FileActor Actor = new(null, "Tester");

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        File.Copy(_library.FullPath("Media/photo.jpg"), _library.FullPath("photo copy.jpg"));
        Directory.CreateDirectory(_library.FullPath("Ignored"));
        File.Copy(_library.FullPath("Media/photo.jpg"), _library.FullPath("Ignored/skip.jpg"));
        _services = await CoreServices.CreateAsync(_library, s => s["Sfe:Scan:IgnoredFiles:0"] = "skip.jpg");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task RefusalsSayWhichPathAndWhy()
    {
        await RefusedAsync(
            "Nope.jpg",
            "Media/photo.jpg",
            DuplicateRemovalStatus.Invalid,
            "“Nope.jpg” is not a file of the library.",
            "path"
        );
        await RefusedAsync(
            "Media",
            "Media/photo.jpg",
            DuplicateRemovalStatus.Invalid,
            "“Media” is not a file of the library.",
            "path"
        );
        await RefusedAsync(
            "photo copy.jpg",
            "../index.db",
            DuplicateRemovalStatus.Invalid,
            "“../index.db” is not a file of the library.",
            "keep"
        );
        await RefusedAsync(
            "photo copy.jpg",
            "photo copy.jpg",
            DuplicateRemovalStatus.Invalid,
            "Both paths lead to the same file (through a folder link): deleting one would delete the only copy.",
            "keep"
        );
        await RefusedAsync(
            "photo copy.jpg",
            "RFile1.txt",
            DuplicateRemovalStatus.Invalid,
            "The files are not identical: their content differs past the part the fingerprint covers. "
                + "Nothing was deleted.",
            "keep"
        );
        await RefusedAsync(
            "photo copy.jpg",
            "Ignored/skip.jpg",
            DuplicateRemovalStatus.Invalid,
            "“Ignored/skip.jpg” cannot be indexed (ignored, or its path is too long), so it cannot take the tags.",
            "keep"
        );

        Assert.IsTrue(File.Exists(_library.FullPath("photo copy.jpg")));
    }

    [TestMethod]
    public async Task TurnedOffItSaysWhereToTurnItOn()
    {
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, s =>
            s["Sfe:FileTracking:Duplicates:AllowRemove"] = "false"
        );

        await RefusedAsync(
            "Nope.jpg",
            "Media/photo.jpg",
            DuplicateRemovalStatus.Disabled,
            "Removing duplicates is turned off (Administration › Duplicates & moves › Settings).",
            null
        );
    }

    [TestMethod]
    public async Task AnIgnoredCopyIsRemovedWithoutAnIndexRow()
    {
        var result = await _services
            .Get<DuplicateRemover>()
            .RemoveAsync("Ignored/skip.jpg", "photo copy.jpg", Actor, TestContext.CancellationToken);

        Assert.AreEqual(DuplicateRemovalStatus.Removed, result.Status, result.Error);
        Assert.AreEqual("photo copy.jpg", result.Kept!.Path);
        Assert.IsEmpty(result.Kept.Tags);
        Assert.IsNotNull(result.TrashId);
        Assert.IsFalse(File.Exists(_library.FullPath("Ignored/skip.jpg")));
    }

    private async Task RefusedAsync(
        string remove,
        string keep,
        DuplicateRemovalStatus status,
        string error,
        string? field
    )
    {
        var result = await _services
            .Get<DuplicateRemover>()
            .RemoveAsync(remove, keep, Actor, TestContext.CancellationToken);

        Assert.AreEqual(status, result.Status, result.Error);
        Assert.AreEqual(error, result.Error);
        Assert.AreEqual(field, result.Field);
        Assert.IsNull(result.Kept);
        Assert.IsNull(result.TrashId);
    }
}
