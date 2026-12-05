using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// The health flags a scan writes (<see cref="FileEntry.HealthFlags"/>): content that isn't what its extension says,
/// names other systems refuse; filled for files indexed before them by the next scan, without any other change.
/// </summary>
[TestClass]
public sealed class HealthFlagTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        await UseServicesAsync();
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task FlagsContentThatIsNotWhatItsExtensionSays()
    {
        TestSamples.CopyTo("testsrc-64x48-still.png", _library.FullPath("Health/picture.png"));
        TestSamples.CopyTo("testsrc-64x48-still.png", _library.FullPath("Health/picture.mp4"));
        TestSamples.CopyTo("testsrc-1s-320x180.mp4", _library.FullPath("Health/clip.mp4"));
        TestSamples.CopyTo("testsrc-1s-320x180.mp4", _library.FullPath("Health/clip.m4a"));
        TestSamples.CopyTo("testsrc-1s-320x180.mp4", _library.FullPath("Health/clip.jpg"));
        TestSamples.CopyTo("sine-440hz-2s.wav", _library.FullPath("Health/sound.wav"));
        _library.AddFile("Health/empty.jpg", 0);

        await ScanAsync();

        CollectionAssert.AreEquivalent(
            (string[])["Health/picture.mp4", "Health/clip.jpg", .. FixtureMedia],
            await SearchPathsAsync("health:badext")
        );
    }

    [TestMethod]
    public async Task ChecksTheContentWithoutFingerprintsToo()
    {
        await UseServicesAsync(settings => settings["Sfe:Scan:ComputeHashes"] = "false");
        TestSamples.CopyTo("testsrc-64x48-still.png", _library.FullPath("Health/picture.mp4"));

        await ScanAsync();

        CollectionAssert.AreEquivalent(
            (string[])["Health/picture.mp4", .. FixtureMedia],
            await SearchPathsAsync("health:badext")
        );
    }

    [TestMethod]
    public async Task FlagsNamesOtherSystemsRefuse()
    {
        // Each system can only hold the names the other refuses: Windows a name of 260 bytes in UTF-8, Linux a "?".
        var refused = OperatingSystem.IsWindows() ? new string('я', 130) + ".txt" : "what?.txt";
        _library.AddFile("Health/" + refused, 10);
        _library.AddFile("Health/fine name.txt", 10);

        await ScanAsync();

        CollectionAssert.AreEquivalent(new[] { "Health/" + refused }, await SearchPathsAsync("health:name"));
        Assert.Contains("Health/fine name.txt", await SearchPathsAsync("-health:name"));
    }

    [TestMethod]
    public async Task HealthTempFindsTemporaryAndJunkFilesByTheirNames()
    {
        // Hidden files are indexed only with this setting (on Linux, every name starting with a dot is hidden).
        await UseServicesAsync(settings => settings["Sfe:ShowHiddenItems"] = "true");
        string[] junk =
        [
            "Junk/report.tmp",
            "Junk/download.ISO.crdownload",
            "Junk/movie.part",
            "Junk/Thumbs.db",
            "Junk/desktop.ini",
            "Junk/.DS_Store",
            "Junk/._photo.jpg",
            "Junk/._notes",
            "Junk/~$report.docx",
            "Junk/.~lock.report.odt#",
        ];
        string[] kept = ["Junk/thumbs.db.txt", "Junk/my desktop.ini.bak", "Junk/report~.docx", "Junk/temporary.txt"];
        foreach (var name in junk.Concat(kept))
            _library.AddFile(name, 10);

        await ScanAsync();

        CollectionAssert.AreEquivalent(junk, await SearchPathsAsync("health:temp"));
        CollectionAssert.IsSubsetOf(kept, await SearchPathsAsync("-health:temp"));
    }

    [TestMethod]
    public async Task TheNextScanFlagsFilesIndexedBeforeTheFlagsExisted()
    {
        await ScanAsync();
        await using (var db = await CreateDbAsync())
            await db.Files.ExecuteUpdateAsync(s => s.SetProperty(f => f.HealthFlags, (int?)null), Token);
        Assert.IsEmpty(await SearchPathsAsync("health:badext"), "Not checked yet: nothing flagged.");
        Assert.HasCount(21, await SearchPathsAsync("-health:badext"), "Not checked yet is not flagged.");

        await ScanAsync();

        CollectionAssert.AreEquivalent(FixtureMedia, await SearchPathsAsync("health:badext"));
        await using (var db = await CreateDbAsync())
            Assert.IsFalse(await db.Files.AnyAsync(f => f.HealthFlags == null, Token), "Every file is checked.");
    }

    [TestMethod]
    public async Task ARenamedFileIsCheckedAgainByTheNextScan()
    {
        await ScanAsync();
        var photo = _library.FullPath("Media/photo.jpg");
        var renamed = _library.FullPath("Media/photo.txt");
        File.Move(photo, renamed);
        await _services.Get<Core.Files.MovedPaths.IndexRowMoves>().MoveAsync(photo, renamed, false, Token);
        await using (var db = await CreateDbAsync())
        {
            var flags = await db.Files.Where(f => f.FullName == renamed).Select(f => f.HealthFlags).SingleAsync(Token);
            Assert.IsNull(flags, "Its flags were about its old name.");
        }

        await ScanAsync();

        CollectionAssert.DoesNotContain(await SearchPathsAsync("health:badext"), "Media/photo.txt");
    }

    [TestMethod]
    public async Task AddsTheColumnToAnExistingSqliteIndex()
    {
        TestLibrary.RequireSqlite();
        // The index as 2.0 made it, with its files.
        await ScanAsync();
        await using (var db = await CreateDbAsync())
            await db.Database.ExecuteSqlAsync($"ALTER TABLE Files DROP COLUMN HealthFlags", Token);

        await _services.Get<DatabaseInitializer>().InitializeAsync(Token);

        await using (var db = await CreateDbAsync())
        {
            Assert.AreEqual(21, await db.Files.CountAsync(Token), "The indexed files are kept.");
            Assert.IsFalse(await db.Files.AnyAsync(f => f.HealthFlags != null, Token), "Checked by the next scan.");
        }
        await ScanAsync();
        CollectionAssert.AreEquivalent(FixtureMedia, await SearchPathsAsync("health:badext"));
    }

    /// <summary>The library's media: text named as pictures and videos.</summary>
    private static readonly string[] FixtureMedia =
    [
        "Media/photo.jpg",
        "Media/Holiday 2020.mp4",
        "Media/Episode 2.mkv",
        "Media/Episode 10.mkv",
    ];

    private async Task UseServicesAsync(Action<IDictionary<string, string?>>? configure = null)
    {
        if (_services is not null)
            await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, configure);
    }

    private async Task ScanAsync()
    {
        var progress = new ScanProgress();
        await _services.Get<DirectoryIndexer>().IndexAsync(_library.Root, true, progress, Token);
        Assert.AreEqual(0, progress.Errors);
    }

    private async Task<string[]> SearchPathsAsync(string query) =>
        [
            .. (
                await _services
                    .Get<FileSearchService>()
                    .SearchAsync(new SearchAsk { Query = query, Limit = 100 }, Token)
            )!.Items.Select(i => i.Path),
        ];

    private Task<SfeDbContext> CreateDbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
}
