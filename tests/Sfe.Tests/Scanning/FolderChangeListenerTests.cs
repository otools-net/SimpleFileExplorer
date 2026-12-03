using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Library.Watching;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// A listener of folder changes that throws (<see cref="LibraryBrowser.FolderChanged"/>,
/// <see cref="FolderWatchers.Changed"/>): the others are still told, and what it threw is in the log.
/// </summary>
[TestClass]
public sealed class FolderChangeListenerTests
{
    private static readonly FolderWatchTimings Quick = new(
        Settle: TimeSpan.FromMilliseconds(50),
        MinGap: TimeSpan.FromMilliseconds(100),
        PollEvery: TimeSpan.FromMilliseconds(200),
        OwnChangeWindow: TimeSpan.FromSeconds(1)
    );

    private readonly WarningLog _log = new();
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library, logging: _log.AddTo);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
        _log.Dispose();
    }

    [TestMethod]
    public void AFolderChangedBySfeIsToldToTheOthersWhenAListenerFails()
    {
        var browser = _services.Get<LibraryBrowser>();
        var told = new List<string>();
        browser.FolderChanged += _ => throw new InvalidOperationException("The feed is gone.");
        browser.FolderChanged += told.Add;

        browser.Invalidate(_library.FullPath("ChildDir"));

        CollectionAssert.AreEqual(new[] { "ChildDir" }, told);
        AssertLogged("ChildDir");
    }

    [TestMethod]
    public async Task AFolderChangedOutsideSfeIsToldToTheOthersWhenAListenerFails()
    {
        using var factory = LoggerFactory.Create(_log.AddTo);
        using var watchers = new FolderWatchers(
            _services.Get<LibraryPaths>(),
            _services.Get<LibraryBrowser>(),
            factory.CreateLogger<FolderWatchers>()
        )
        {
            Timings = Quick,
            PollOnly = true,
        };
        var told = new System.Collections.Concurrent.ConcurrentQueue<string>();
        watchers.Changed += _ => throw new InvalidOperationException("The feed is gone.");
        watchers.Changed += told.Enqueue;
        using var watch = watchers.Watch("ChildDir");

        // The first poll starts on another thread: a file written before it is not a change.
        for (var i = 0; i < 30 && !told.Contains("ChildDir"); i++)
        {
            _library.AddFile($"ChildDir/outside-{i}.txt", 10 + i);
            await Task.Delay(300, TestContext.CancellationToken);
        }

        Assert.Contains("ChildDir", told);
        AssertLogged("ChildDir");
    }

    private void AssertLogged(string folder) =>
        Assert.IsTrue(
            _log.Entries.Any(e =>
                e.Contains($"learned that the folder {folder} changed") && e.Contains("The feed is gone.")
            ),
            _log.ToString()
        );
}
