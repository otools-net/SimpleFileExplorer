using System.Text.Json;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Trickplay;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Duplicates;

/// <summary>
/// The comparison of <see cref="SimilarVideoFinder"/> and its pages, on trickplay written by the test (made-up
/// fingerprints, no ffmpeg; <see cref="SimilarVideoTests"/> makes real ones).
/// </summary>
[TestClass]
public sealed class SimilarVideoFinderTests
{
    private const int Kb = 1024;

    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private SimilarVideoFinder Finder => _services.Get<SimilarVideoFinder>();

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
    public async Task GroupsComeMostSpaceToWinBackFirstThenByName()
    {
        await AddVideosAsync();

        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;
        var results = (await FindAsync("", null, null))!;

        Assert.AreEqual(SimilarVideoState.Completed, results.Status.State, results.Status.Message);
        Assert.AreEqual(10, results.Status.Total);
        Assert.AreEqual(results.Status.Total, results.Status.Checked);
        // The library's own videos have no trickplay: 10 indexed, 7 compared.
        var summary = results.Summary!;
        Assert.AreEqual(10, summary.Videos);
        Assert.AreEqual(7, summary.Compared);
        Assert.AreEqual(3, summary.Groups);
        Assert.AreEqual(6, summary.Files);
        Assert.AreEqual((100 + 40 + 40) * Kb, summary.WastedBytes);
        Assert.AreEqual(80, summary.MinimumPercent);
        Assert.IsFalse(results.HasMore);
        Assert.IsNull(results.Next);

        CollectionAssert.AreEqual(
            new[] { "Clips/Big/big.mp4", "Clips/A/a.mp4", "Clips/B/b.mp4" },
            results.Groups.Select(g => g.Videos[0].File.Path).ToArray()
        );
        var big = results.Groups[0];
        Assert.AreEqual(2, big.Count);
        Assert.AreEqual(100 * Kb, big.WastedBytes);
        Assert.IsNull(big.Videos[0].Match);
        Assert.AreEqual(600, big.Videos[0].Duration);
        Assert.AreEqual("Clips/Big/big copy.mp4", big.Videos[1].File.Path);
        Assert.AreEqual(100, big.Videos[1].Match);
    }

    [TestMethod]
    public async Task OnlyVideosOfOneIntervalAreCompared()
    {
        _library.AddFile("Clips/ten.mp4", 30 * Kb);
        _library.AddFile("Clips/five.mp4", 20 * Kb);
        await ScanAsync();
        WriteTrickplay("Clips/ten.mp4", interval: 10, seed: 7);
        WriteTrickplay("Clips/five.mp4", interval: 5, seed: 7);

        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;
        var results = (await FindAsync("", null, null))!;

        Assert.AreEqual(2, results.Summary!.Compared);
        Assert.IsEmpty(results.Groups);
    }

    [TestMethod]
    public async Task PagesFollowEachOtherWithinOneComparison()
    {
        await AddVideosAsync();
        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;

        var first = (await FindAsync("", null, 2))!;
        Assert.HasCount(2, first.Groups);
        Assert.IsTrue(first.HasMore);
        Assert.IsNotNull(first.Summary);
        var second = (await FindAsync("", first.Next, 2))!;
        Assert.AreEqual("Clips/B/b.mp4", second.Groups.Single().Videos[0].File.Path);
        Assert.IsNull(second.Summary);
        Assert.IsFalse(second.HasMore);
        Assert.IsNull(second.Next);

        var next = first.Next!;
        var run = next[..next.IndexOf(':')];
        foreach (var cursor in new[] { "1", ":1", "x:1", $"{run}:x", $"{run}:-1", $"{int.Parse(run) + 1}:1" })
            Assert.IsNull(await FindAsync("", cursor, 2), cursor);
        Assert.IsNull(await FindAsync("../outside", null, 2));
    }

    [TestMethod]
    public async Task BeforeAnyComparisonOnlyTheFirstPageIsAnswered()
    {
        var results = (await FindAsync("Clips", null, null))!;

        Assert.AreEqual(SimilarVideoState.Idle, results.Status.State);
        Assert.AreEqual("Clips", results.Path);
        Assert.IsNull(results.Summary);
        Assert.IsEmpty(results.Groups);
        Assert.IsFalse(results.HasMore);
        Assert.IsFalse(results.TrickplayEnabled);
        Assert.IsNull(await FindAsync("", "1:0", null));
        Assert.IsFalse(Finder.Cancel());
    }

    [TestMethod]
    public async Task AFolderAndTheVisibleFilesNarrowTheGroups()
    {
        await AddVideosAsync();
        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;

        var inA = (await FindAsync("Clips/A", null, null))!;
        Assert.AreEqual("Clips/A", inA.Path);
        Assert.AreEqual("Clips/A/a.mp4", inA.Groups.Single().Videos[0].File.Path);
        Assert.AreEqual(1, inA.Summary!.Groups);
        Assert.AreEqual(2, inA.Summary.Files);

        // A group with one video left visible is left out; one with all of them stays whole.
        var visible = new PathFilter([new PathRegion("Clips", ["Clips/Big/big copy.mp4"])]);
        var results = (await Finder.FindAsync("", null, null, TestContext.CancellationToken, visible: visible))!;
        CollectionAssert.AreEqual(
            new[] { "Clips/A/a.mp4", "Clips/B/b.mp4" },
            results.Groups.Select(g => g.Videos[0].File.Path).ToArray()
        );
        Assert.AreEqual(2, results.Summary!.Groups);
        Assert.AreEqual(80 * Kb, results.Summary.WastedBytes);
    }

    [TestMethod]
    public async Task AVisibleGroupOfThreeIsCutToTheVideosLeft()
    {
        _library.AddFile("Clips/one.mp4", 30 * Kb);
        _library.AddFile("Clips/two.mp4", 20 * Kb);
        _library.AddFile("Clips/Hidden/three.mp4", 10 * Kb);
        await ScanAsync();
        foreach (var path in new[] { "Clips/one.mp4", "Clips/two.mp4", "Clips/Hidden/three.mp4" })
            WriteTrickplay(path, interval: 10, seed: 3);
        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;

        var visible = new PathFilter([new PathRegion("Clips", ["Clips/Hidden"])]);
        var results = (await Finder.FindAsync("", null, null, TestContext.CancellationToken, visible: visible))!;

        var group = results.Groups.Single();
        Assert.AreEqual(2, group.Count);
        Assert.AreEqual(20 * Kb, group.WastedBytes);
        Assert.AreEqual(20 * Kb, results.Summary!.WastedBytes);
    }

    [TestMethod]
    public async Task VideosNoLongerIndexedAreLeftOutOfTheirGroup()
    {
        await AddVideosAsync();
        Assert.IsTrue(Finder.TryStart());
        await Finder.Completion;

        File.Move(_library.FullPath("Clips/A/a copy.mp4"), _library.FullPath("Clips/A/a moved.mp4"));
        await ScanAsync();
        var results = (await FindAsync("", null, null))!;

        // The comparison still counts the group; its page leaves it out with one video left.
        Assert.AreEqual(3, results.Summary!.Groups);
        CollectionAssert.AreEqual(
            new[] { "Clips/Big/big.mp4", "Clips/B/b.mp4" },
            results.Groups.Select(g => g.Videos[0].File.Path).ToArray()
        );
    }

    [TestMethod]
    public async Task TheMinimumPercentIsKeptAboveTheLowestAndTheRunRecorded()
    {
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, s =>
            s["Sfe:FileTracking:SimilarVideos:MinimumPercent"] = "10"
        );
        await AddVideosAsync();

        Assert.IsTrue(Finder.TryStart(TaskTrigger.Manual));
        Assert.IsFalse(Finder.TryStart());
        await Finder.Completion;
        var results = (await FindAsync("", null, null))!;

        Assert.AreEqual(SimilarVideoFinder.LowestMinimumPercent, results.Summary!.MinimumPercent);
        var runs = await _services
            .Get<TaskHistory>()
            .ListAsync(BackgroundTaskKind.SimilarVideos, null, null, TestContext.CancellationToken);
        var run = runs.Runs.Single();
        Assert.AreEqual(TaskOutcome.Completed, run.Outcome);
        Assert.AreEqual($"{7:N0} of {10:N0} videos compared, {3:N0} groups of similar videos", run.Summary);
    }

    /// <summary>
    /// Three pairs (wasted 100, 40 and 40 KB) and a video alike to none, all with trickplay.
    /// </summary>
    private async Task AddVideosAsync()
    {
        (string Path, int Size, int Seed)[] videos =
        [
            ("Clips/B/b.mp4", 50, 2),
            ("Clips/B/b copy.mp4", 40, 2),
            ("Clips/A/a.mp4", 60, 1),
            ("Clips/A/a copy.mp4", 40, 1),
            ("Clips/Big/big copy.mp4", 100, 4),
            ("Clips/Big/big.mp4", 200, 4),
            ("Clips/alone.mp4", 70, 5),
        ];
        foreach (var (path, size, _) in videos)
            _library.AddFile(path, size * Kb);
        await ScanAsync();
        foreach (var (path, _, seed) in videos)
            WriteTrickplay(path, interval: 10, seed: seed);
    }

    /// <summary>Trickplay of 60 frames as <see cref="TrickplayService"/> leaves it (info and fingerprint).</summary>
    private void WriteTrickplay(string path, int interval, int seed)
    {
        const int Frames = 60;
        var video = new FileInfo(_library.FullPath(path));
        var folder = _services.Get<TrickplayService>().GetCacheFolder(video.FullName);
        Directory.CreateDirectory(folder);
        var manifest = new TrickplayManifest(interval, Frames, 3, 2, 64, 36, 10, 1);
        var info = new
        {
            SourceSize = video.Length,
            SourceModified = video.LastWriteTimeUtc.Ticks,
            Key = "test",
            Manifest = manifest,
        };
        File.WriteAllText(
            Path.Combine(folder, "info.json"),
            JsonSerializer.Serialize(info, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        );

        var random = new Random(seed);
        var hashes = new ulong[Frames];
        for (var i = 0; i < Frames; i++)
            hashes[i] = (ulong)random.NextInt64() ^ ((ulong)random.Next(2) << 63);
        new VideoFingerprint(interval, hashes, Enumerable.Repeat((byte)100, Frames).ToArray()).Write(
            Path.Combine(folder, "fingerprint.bin")
        );
    }

    private Task<SimilarVideoResults?> FindAsync(string directory, string? after, int? limit) =>
        Finder.FindAsync(directory, after, limit, TestContext.CancellationToken);

    private async Task ScanAsync()
    {
        var coordinator = _services.Get<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
        Assert.AreEqual(ScanState.Completed, coordinator.Status.State, coordinator.Status.Message);
    }
}
