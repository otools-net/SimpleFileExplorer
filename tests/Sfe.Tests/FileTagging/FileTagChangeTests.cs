using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// The answers of <see cref="TagService.ChangeFileTagsAsync"/> to changes it refuses, word for word, and what an
/// accepted one reports (<see cref="TaggingTests"/> has the rest).
/// </summary>
[TestClass]
public sealed class FileTagChangeTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private TagService Tags => _services.Get<TagService>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _library.AddFile("Ignored/skip.txt", 10);
        _services = await CoreServices.CreateAsync(_library, s => s["Sfe:Scan:IgnoredFiles:0"] = "skip.txt");
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task RefusedChangesSayWhy()
    {
        var favorite = BuiltInTags.Favorite;

        await RefusedAsync(new FileTagChange([], Add: [favorite]), "paths", "Name at least one file.");
        await RefusedAsync(
            new FileTagChange([.. Enumerable.Repeat("RFile1.txt", 1001)], Add: [favorite]),
            "paths",
            "At most 1000 files can be tagged at once."
        );
        await RefusedAsync(
            new FileTagChange(["RFile1.txt", "Media"], Add: [favorite]),
            "paths",
            "“Media” is not a file of the library."
        );
        await RefusedAsync(
            new FileTagChange(["RFile1.txt"], Add: [favorite], Remove: [998, 999]),
            "remove",
            "Tag 998 does not exist."
        );
        await RefusedAsync(
            new FileTagChange(["RFile1.txt"], Add: [999], Remove: [998]),
            "add",
            "Tag 999 does not exist."
        );
        await RefusedAsync(
            new FileTagChange(["RFile1.txt", "Ignored/skip.txt"], Add: [favorite]),
            "paths",
            "“Ignored/skip.txt” cannot be indexed (ignored, or its path is too long), so it cannot be tagged."
        );

        Assert.IsEmpty((await Tags.GetFileTagsAsync("RFile1.txt", TestContext.CancellationToken))!.Tags);
    }

    [TestMethod]
    public async Task AChangeReportsWhatItAddedRemovedAndEachFilesTags()
    {
        await ChangeAsync(new FileTagChange(["RFile1.txt"], Add: [BuiltInTags.Archived]));

        var result = await ChangeAsync(
            new FileTagChange(
                ["Media/photo.jpg", "RFile1.txt", "RFile1.txt"],
                Add: [BuiltInTags.Favorite],
                Remove: [BuiltInTags.Archived, BuiltInTags.Favorite]
            )
        );

        Assert.AreEqual(2, result.Added);
        Assert.AreEqual(1, result.Removed);
        CollectionAssert.AreEqual(
            new[] { "Media/photo.jpg", "RFile1.txt" },
            result.Files.Select(f => f.Path).ToArray()
        );
        Assert.IsTrue(result.Files.All(f => f.Tags.Single().Id == BuiltInTags.Favorite));
    }

    private async Task RefusedAsync(FileTagChange change, string field, string message)
    {
        var (result, errors) = await Tags.ChangeFileTagsAsync(change, TestContext.CancellationToken);

        Assert.IsNull(result);
        CollectionAssert.AreEqual(new[] { field }, errors!.Keys.ToArray());
        CollectionAssert.AreEqual(new[] { message }, errors[field]);
    }

    private async Task<FileTagChangeResult> ChangeAsync(FileTagChange change)
    {
        var (result, errors) = await Tags.ChangeFileTagsAsync(change, TestContext.CancellationToken);
        Assert.IsNotNull(result, errors is null ? null : string.Join(" ", errors.SelectMany(e => e.Value)));
        return result;
    }
}
