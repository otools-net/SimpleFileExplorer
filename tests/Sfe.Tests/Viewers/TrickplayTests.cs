using Otools.Net.Sfe.Core.Tasks;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Core.Trickplay;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>
/// Background trickplay generation with a real ffmpeg: set <c>SFE_TEST_FFMPEG</c> to its path, or put it on PATH.
/// Inconclusive without it.
/// </summary>
[TestClass]
public sealed class TrickplayTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;
    private CancellationTokenSource _stop = null!;
    private Task _worker = Task.CompletedTask;

    public TestContext TestContext { get; set; } = null!;

    private TrickplayService Trickplay => _services.Get<TrickplayService>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library, s =>
        {
            s["Sfe:Thumbnails:FfmpegPath"] = Environment.GetEnvironmentVariable("SFE_TEST_FFMPEG")
                is { Length: > 0 } path
                ? path
                : "ffmpeg";
            s["Sfe:Trickplay:Enabled"] = "true";
            s["Sfe:Trickplay:Folders:0"] = "Media";
            s["Sfe:Trickplay:ExcludedFolders:0"] = "Media/Skipped";
            s["Sfe:Trickplay:IntervalSeconds"] = "1";
            s["Sfe:Trickplay:Width"] = "64";
            s["Sfe:Trickplay:Columns"] = "3";
            s["Sfe:Trickplay:Rows"] = "2";
        });
        if (!_services.Get<Ffmpeg>().IsAvailable)
            Assert.Inconclusive("ffmpeg not found: set SFE_TEST_FFMPEG to run the trickplay tests.");
        _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (_stop is not null)
        {
            await _stop.CancelAsync();
            await _worker;
            _stop.Dispose();
        }

        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task PassGeneratesTheVideosOfTheConfiguredFolders()
    {
        AddVideo("Media/clip.mp4", seconds: 7.5);
        AddVideo("Other/outside.mp4", seconds: 2);

        _worker = Trickplay.RunAsync(_stop.Token);
        var status = await WaitAsync(s => s.LastPassFinished is not null);

        var manifest = Trickplay.Get("Media/clip.mp4");
        Assert.IsNotNull(manifest);
        Assert.AreEqual(8, manifest.Count); // seconds 0 to 7
        Assert.AreEqual(2, manifest.Sheets); // 6 frames per sheet
        Assert.AreEqual(64, manifest.TileWidth);
        Assert.AreEqual(36, manifest.TileHeight);
        Assert.IsNotNull(Trickplay.GetSheet("Media/clip.mp4", 1));
        Assert.IsNull(Trickplay.GetSheet("Media/clip.mp4", 2));

        // The fixture's other "videos" are not real ones: recorded as failed, not tried again by the next pass.
        Assert.AreEqual(1, status.Generated);
        Assert.AreEqual(3, status.Failed);
        Assert.IsNull(Trickplay.Get("Media/Episode 2.mkv"));

        // Outside the configured folders: neither generated nor queued when asked for.
        Assert.IsNull(Trickplay.Get("Other/outside.mp4"));
        Assert.IsFalse(Directory.Exists(Trickplay.GetCacheFolder(_library.FullPath("Other/outside.mp4"))));
        Assert.AreEqual(0, Trickplay.Status.Queued);

        // The activity lists what was done, nothing is left waiting.
        var activity = Trickplay.GetActivity(10);
        Assert.IsFalse(activity.Status.Discovering);
        Assert.AreEqual(0, activity.Status.Pending);
        Assert.IsEmpty(activity.Pending);
        Assert.IsEmpty(activity.Running);
        Assert.HasCount(4, activity.Recent);
        Assert.IsTrue(activity.Recent.Single(r => r.Path == "Media/clip.mp4").Succeeded);
        Assert.IsTrue(activity.Recent.Where(r => !r.Succeeded).All(r => !string.IsNullOrEmpty(r.Error)));
        Assert.IsEmpty(Trickplay.GetStates(["Media/clip.mp4", "Media/Episode 2.mkv"]));
    }

    [TestMethod]
    public async Task ExcludedFoldersGetNoTrickplay()
    {
        AddVideo("Media/clip.mp4", seconds: 2);
        AddVideo("Media/Skipped/Deeper/skipped.mp4", seconds: 2);

        _worker = Trickplay.RunAsync(_stop.Token);
        await WaitAsync(s => s.LastPassFinished is not null);

        Assert.IsNotNull(Trickplay.Get("Media/clip.mp4"));
        // Neither by the pass nor when the player asks for it.
        Assert.IsNull(Trickplay.Get("Media/Skipped/Deeper/skipped.mp4"));
        Assert.AreEqual(0, Trickplay.Status.Queued);
        Assert.IsFalse(
            Directory.Exists(Trickplay.GetCacheFolder(_library.FullPath("Media/Skipped/Deeper/skipped.mp4")))
        );
        Assert.IsFalse(
            Trickplay.GetActivity(10).Recent.Any(r => r.Path.StartsWith("Media/Skipped", StringComparison.Ordinal))
        );
    }

    [TestMethod]
    public async Task RequestedVideoShowsAsWaitingUntilDone()
    {
        AddVideo("Media/later.mp4", seconds: 3);

        // A thumbnail's hover preview only looks.
        Assert.IsNull(Trickplay.Get("Media/later.mp4", queue: false));
        Assert.IsEmpty(Trickplay.GetStates(["Media/later.mp4"]));

        // Queued by the player's request; the worker isn't started yet, so it stays waiting.
        Assert.IsNull(Trickplay.Get("Media/later.mp4"));
        var states = Trickplay.GetStates(["Media/later.mp4", "Media/missing.mp4", "../outside.mp4"]);
        Assert.HasCount(1, states);
        Assert.AreEqual(TrickplayFileState.Pending, states["Media/later.mp4"]);
        CollectionAssert.AreEqual(new[] { "Media/later.mp4" }, Trickplay.GetActivity(10).Queued.ToArray());

        _worker = Trickplay.RunAsync(_stop.Token);
        await WaitAsync(_ => Trickplay.GetStates(["Media/later.mp4"]).Count == 0);
        Assert.IsNotNull(Trickplay.Get("Media/later.mp4"));
        Assert.IsTrue(Trickplay.GetActivity(10).Recent.Single(r => r.Path == "Media/later.mp4").Succeeded);
    }

    [TestMethod]
    public async Task ChangedVideoIsQueuedWhenRequestedAndKeepsNoStaleTrickplay()
    {
        _worker = Trickplay.RunAsync(_stop.Token);
        await WaitAsync(s => s.LastPassFinished is not null);
        Assert.IsNull(Trickplay.Get("Media/later.mp4"));

        // Added after the pass: the player's request queues it right away.
        AddVideo("Media/later.mp4", seconds: 3);
        Assert.IsNull(Trickplay.Get("Media/later.mp4"));
        await WaitAsync(_ => Trickplay.Get("Media/later.mp4") is not null);
        Assert.AreEqual(3, Trickplay.Get("Media/later.mp4")!.Count);

        // Replaced by another video: the old frames are not served while the new ones are made.
        AddVideo("Media/later.mp4", seconds: 5);
        File.SetLastWriteTimeUtc(_library.FullPath("Media/later.mp4"), DateTime.UtcNow.AddMinutes(1));
        var refreshed = Trickplay.Get("Media/later.mp4");
        Assert.IsTrue(refreshed is null || refreshed.Count == 5);
        await WaitAsync(_ => Trickplay.Get("Media/later.mp4")?.Count == 5);
    }

    [TestMethod]
    public async Task OldSheetHeldOpenDelaysTheNewTrickplayButDoesNotFailIt()
    {
        // Elsewhere an open file doesn't keep its folder from being replaced: the new trickplay never waits.
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("Only Windows keeps a folder holding an open file from being deleted.");
        _worker = Trickplay.RunAsync(_stop.Token);
        await WaitAsync(s => s.LastPassFinished is not null);
        AddVideo("Media/later.mp4", seconds: 3);
        await WaitAsync(_ => Trickplay.Get("Media/later.mp4") is not null);
        var failed = Trickplay.Status.Failed;

        // A sheet being served (or scanned by an antivirus) while the new trickplay replaces the old one: on Windows
        // the old folder can't be deleted until it is closed.
        var cache = Trickplay.GetCacheFolder(_library.FullPath("Media/later.mp4"));
        await using (
            var held = new FileStream(Path.Combine(cache, "0.jpg"), FileMode.Open, FileAccess.Read, FileShare.Read)
        )
        {
            AddVideo("Media/later.mp4", seconds: 5);
            File.SetLastWriteTimeUtc(_library.FullPath("Media/later.mp4"), DateTime.UtcNow.AddMinutes(1));
            Trickplay.Get("Media/later.mp4");
            // The new trickplay is complete and waits for the old one to go.
            await WaitAsync(_ => File.Exists(Path.Combine(cache + ".tmp", "info.json")));
            await Task.Delay(300, TestContext.CancellationToken);
        }

        await WaitAsync(_ => Trickplay.Get("Media/later.mp4")?.Count == 5);
        Assert.AreEqual(failed, Trickplay.Status.Failed);
    }

    [TestMethod]
    public async Task PassesAreRecordedAndFailuresRememberedUntilTheVideoChanges()
    {
        AddVideo("Media/clip.mp4", seconds: 2);

        _worker = Trickplay.RunAsync(_stop.Token);
        // Its run is recorded once the pass is over (PassStarted gone).
        var first = await WaitAsync(s => s.LastPassFinished is not null && s.PassStarted is null);

        // What the video and its sheets left: the settings that made them, a fingerprint, no temporary folder.
        var cache = Trickplay.GetCacheFolder(_library.FullPath("Media/clip.mp4"));
        StringAssert.Contains(File.ReadAllText(Path.Combine(cache, "info.json")), "\"key\":\"1|64|3|2|True\"");
        Assert.IsTrue(File.Exists(Path.Combine(cache, "fingerprint.bin")));
        Assert.IsFalse(Directory.Exists(cache + ".tmp"));
        // A fake video: its failure is written down with the settings it failed with, and no sheets.
        var failedCache = Trickplay.GetCacheFolder(_library.FullPath("Media/Episode 2.mkv"));
        var failure = File.ReadAllText(Path.Combine(failedCache, "info.json"));
        StringAssert.Contains(failure, "\"key\":\"1|64|3|2|True|");
        StringAssert.Contains(failure, "\"manifest\":null");
        Assert.IsEmpty(Directory.GetFiles(failedCache, "*.jpg"));
        Assert.IsFalse(Directory.Exists(failedCache + ".tmp"));
        StringAssert.StartsWith(
            Trickplay.GetActivity(10).Recent.Single(r => r.Path == "Media/Episode 2.mkv").Error,
            "ffmpeg exited with "
        );

        // The next pass checks every video again, and makes nothing: failures are not tried again.
        Assert.IsTrue(Trickplay.RequestPass(TaskTrigger.Manual));
        var second = await WaitAsync(s => s.LastPassFinished > first.LastPassFinished && s.PassStarted is null);
        Assert.AreEqual(first.Checked, second.Checked);
        Assert.AreEqual(0, second.Generated);
        Assert.AreEqual(0, second.Failed);

        var runs = (
            await _services
                .Get<TaskHistory>()
                .ListAsync(BackgroundTaskKind.Trickplay, null, null, TestContext.CancellationToken)
        ).Runs;
        Assert.HasCount(2, runs);
        Assert.IsTrue(runs.All(r => r.Outcome == TaskOutcome.Completed));
        Assert.AreEqual(TaskTrigger.Manual, runs[0].Trigger);
        Assert.AreEqual($"{first.Checked:N0} videos checked, {0:N0} created, {0:N0} failed", runs[0].Summary);
        Assert.AreEqual($"{first.Checked:N0} videos checked, {1:N0} created, {3:N0} failed", runs[1].Summary);
    }

    private Task<TrickplayStatus> WaitAsync(Func<TrickplayStatus, bool> condition) =>
        SlowWork.UntilAsync(() => Trickplay.Status, condition, 60, "trickplay", TestContext.CancellationToken);

    /// <summary>
    /// A small test pattern video of 2, 3, 5 or 7.5 seconds with a key frame every second (tests/samples/media).
    /// </summary>
    private void AddVideo(string relativePath, double seconds) =>
        TestSamples.CopyTo(
            $"testsrc-{seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}s-keyframes.mp4",
            _library.FullPath(relativePath)
        );
}
