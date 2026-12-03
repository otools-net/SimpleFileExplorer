using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// What <see cref="TagService.AttachIndexDataAsync"/> adds to listed items: index presence, folder counts, media
/// sizes and durations, tags.
/// </summary>
[TestClass]
public sealed class AttachIndexDataTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private TagService Tags => _services.Get<TagService>();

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
    public async Task IndexedFoldersCountWhatTheyHoldDirectly()
    {
        Directory.CreateDirectory(_library.FullPath("Empty"));
        await ScanAsync("");
        Directory.CreateDirectory(_library.FullPath("After the scan"));

        var root = await AttachAsync("");

        // RepeatedDir: two files and two folders; the files of its folders are not counted.
        Assert.AreEqual(4, Item(root, "RepeatedDir").IndexedItems);
        Assert.IsTrue(Item(root, "RepeatedDir").Indexed);
        Assert.AreEqual(2, Item(root, "ChildDir").IndexedItems);
        Assert.AreEqual(0, Item(root, "Empty").IndexedItems);
        Assert.IsTrue(Item(root, "Empty").Indexed);
        Assert.IsFalse(Item(root, "After the scan").Indexed);
        Assert.IsNull(Item(root, "After the scan").IndexedItems);
        // Folders get no tags.
        Assert.IsNull(Item(root, "ChildDir").Tags);
        Assert.IsTrue(Item(root, "RFile1.txt").Indexed);
        Assert.IsEmpty(Item(root, "RFile1.txt").Tags!);
    }

    [TestMethod]
    public async Task AListingOfFoldersOnlyIsMarkedToo()
    {
        await ScanAsync("RepeatedDir/ChildDir");

        var folders = (await AttachAsync("RepeatedDir")).Where(i => i.Kind == ItemKind.Directory).ToList();
        var listed = await Tags.AttachIndexDataAsync(folders, TestContext.CancellationToken);

        Assert.IsTrue(Item(listed, "ChildDir").Indexed);
        Assert.AreEqual(2, Item(listed, "ChildDir").IndexedItems);
        Assert.IsFalse(Item(listed, "RepeatedDir").Indexed);
    }

    [TestMethod]
    public async Task OnlyMediaFilesGetTheirSizeAndDuration()
    {
        await ScanAsync("");
        await SetMediaAsync("Media/photo.jpg", 640, 480, 0);
        await SetMediaAsync("Media/Holiday 2020.mp4", 0, 720, 12.5);
        await SetMediaAsync("Media/Episode 2.mkv", 1920, 1080, 30);
        await SetMediaAsync("RFile1.txt", 10, 10, 5);

        var media = await AttachAsync("Media");
        var root = await AttachAsync("");

        Assert.AreEqual(640, Item(media, "photo.jpg").Width);
        Assert.AreEqual(480, Item(media, "photo.jpg").Height);
        Assert.IsNull(Item(media, "photo.jpg").Duration);
        // A size with a zero side is unknown.
        Assert.IsNull(Item(media, "Holiday 2020.mp4").Width);
        Assert.IsNull(Item(media, "Holiday 2020.mp4").Height);
        Assert.AreEqual(12.5, Item(media, "Holiday 2020.mp4").Duration);
        Assert.AreEqual(1920, Item(media, "Episode 2.mkv").Width);
        Assert.AreEqual(30, Item(media, "Episode 2.mkv").Duration);
        Assert.IsTrue(Item(root, "RFile1.txt").Indexed);
        Assert.IsNull(Item(root, "RFile1.txt").Width);
        Assert.IsNull(Item(root, "RFile1.txt").Duration);
    }

    [TestMethod]
    public async Task TagsComeSortedForEachFile()
    {
        var holiday = (await Tags.CreateAsync(new TagInput("Holiday"), TestContext.CancellationToken)).Tag!.Id;
        await TagAsync(["Media/photo.jpg"], BuiltInTags.Favorite, holiday);
        await TagAsync(["Media/Episode 2.mkv"], holiday);

        var media = await AttachAsync("Media");

        CollectionAssert.AreEqual(
            new[] { "Favorite", "Holiday" },
            Item(media, "photo.jpg").Tags!.Select(t => t.Name).ToArray()
        );
        Assert.AreEqual("Holiday", Item(media, "Episode 2.mkv").Tags!.Single().Name);
        Assert.IsEmpty(Item(media, "Episode 10.mkv").Tags!);
        Assert.IsFalse(Item(media, "Episode 10.mkv").Indexed);
    }

    [TestMethod]
    public async Task ItemsOutsideTheLibraryAreLeftAsTheyAre()
    {
        IReadOnlyList<LibraryItem> items =
        [
            new("outside", "../outside", ItemKind.Directory, null, null, null),
            new("outside.txt", "../outside.txt", ItemKind.File, "txt", 1, null),
        ];

        var listed = await Tags.AttachIndexDataAsync(items, TestContext.CancellationToken);

        Assert.AreSame(items, listed);
        Assert.IsNull(listed[1].Indexed);
        Assert.IsNull(listed[1].Tags);
    }

    private async Task<IReadOnlyList<LibraryItem>> AttachAsync(string folder) =>
        await Tags.AttachIndexDataAsync(
            _services.Get<LibraryBrowser>().List(folder, 0, 100)!.Items,
            TestContext.CancellationToken
        );

    private static LibraryItem Item(IReadOnlyList<LibraryItem> items, string name) => items.Single(i => i.Name == name);

    private async Task SetMediaAsync(string path, int width, int height, double duration)
    {
        var fullName = _library.FullPath(path);
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        await db
            .Files.Where(f => f.FullName == fullName)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(f => f.Width, (int?)width)
                        .SetProperty(f => f.Height, (int?)height)
                        .SetProperty(f => f.Duration, (double?)duration),
                TestContext.CancellationToken
            );
    }

    private async Task TagAsync(string[] paths, params int[] tags)
    {
        var (result, errors) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(paths, Add: tags),
            TestContext.CancellationToken
        );
        Assert.IsNotNull(result, errors is null ? null : string.Join(" ", errors.SelectMany(e => e.Value)));
    }

    private async Task ScanAsync(string path)
    {
        var coordinator = _services.Get<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(path));
        await coordinator.Completion!;
        Assert.AreEqual(ScanState.Completed, coordinator.Status.State, coordinator.Status.Message);
    }
}
