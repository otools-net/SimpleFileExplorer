using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Connections.Indexing;
using Otools.Net.Sfe.Core.Connections.Indexing.IndexListings;
using Otools.Net.Sfe.Core.Connections.Indexing.Syncing;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// What the name filter costs on a folder of <see cref="Items"/> items (agents/docs/features/folder-filter.md): a
/// library folder listed from the disk, and a connection's folder listed from the index. A measurement, not a check:
/// it runs only when <c>SFE_MEASURE_FOLDER_FILTER</c> is set (inconclusive otherwise), and writes its times to
/// <c>&lt;tmp&gt;/sfe-folder-filter-cost.txt</c>. On PostgreSQL through <c>agents/tools/postgres-check/tests.sh</c>.
/// </summary>
[TestClass]
public sealed class FolderNameFilterCostTests
{
    private const int Items = 100_000;
    private const int Page = 200;
    private const int Runs = 5;

    private static readonly string[] Texts = ["clip", "07", "12345", "nothing like it"];

    private readonly List<string> _lines = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        if (Environment.GetEnvironmentVariable("SFE_MEASURE_FOLDER_FILTER") is not { Length: > 0 })
            Assert.Inconclusive("A measurement: set SFE_MEASURE_FOLDER_FILTER to run it.");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_lines.Count > 0)
            File.AppendAllLines(Path.Combine(Path.GetTempPath(), "sfe-folder-filter-cost.txt"), _lines);
    }

    [TestMethod]
    public async Task ALibraryFolderListedFromTheDisk()
    {
        using var library = new TestLibrary();
        Directory.CreateDirectory(library.FullPath("Big"));
        for (var n = 0; n < Items; n++)
            File.WriteAllBytes(library.FullPath($"Big/{NameOf(n)}"), []);
        await using var services = await CoreServices.CreateAsync(library);
        var browser = services.Get<LibraryBrowser>();

        Time("library, no filter, first page (reads the disk)", () => browser.List("Big", 0, Page));
        Time("library, no filter, next page", () => browser.List("Big", Page, Page));
        foreach (var text in Texts)
        {
            var names = NameFilter.Of(text);
            var total = browser.List(new FolderPageAsk("Big", 0, Page, names), null, null)!.Total;
            // Another case each run: the same matches, but not those kept with the listing.
            var run = 0;
            Time($"library, \"{text}\" ({total} matches), first page", () =>
                browser.List(new FolderPageAsk("Big", 0, Page, NameFilter.Of(CaseOf(text, run++))), null, null)
            );
            var next = new FolderPageAsk("Big", Page, Page, names);
            Time($"library, \"{text}\", next page", () => browser.List(next, null, null));
        }
    }

    [TestMethod]
    public async Task AConnectionsFolderListedFromItsIndex()
    {
        using var library = new TestLibrary();
        await using var services = await CoreServices.CreateAsync(library);
        var provider = new FakeProvider();
        var account = provider.Account("acct").WithFolder("Big");
        for (var n = 0; n < Items; n++)
            account.WithFile($"Big/{NameOf(n)}", "x");
        var target = new ConnectionIndexTarget(7, "", "account", provider.Capabilities, false);
        await using var storage = new FakeStorage(account, "", provider.Capabilities);
        var sync = Stopwatch.StartNew();
        await services.Get<ConnectionIndexer>().SyncAsync(target, new RecordingIndexSource(storage), new(), Token);
        _lines.Add($"{TestLibraryProvider()}: index of {Items} files synced in {sync.ElapsedMilliseconds} ms");
        var listings = services.Get<RemoteIndexListings>();

        foreach (var text in Texts.Prepend(null))
        {
            var query = new RemoteListingQuery(7, "Big", 0, Page, Names: NameFilter.Of(text));
            var asked = new IndexListingQuery(query, target, null, new HashSet<string>(), false);
            var first = await listings.ListAsync(asked, Token);
            await TimeAsync($"index, \"{text}\" ({first!.Total} matches), first page with its count", () =>
                listings.ListAsync(asked, Token)
            );
            await TimeAsync($"index, \"{text}\", next page (by key)", () =>
                listings.ListAsync(asked with { Query = query with { Offset = Page } }, Token)
            );
        }
        SqliteConnection.ClearAllPools();
    }

    private static string NameOf(int n) => n % 3 == 0 ? $"clip {n:000000}.mp4" : $"photo {n:000000}.jpg";

    /// <summary><paramref name="text"/> with its letters in the case of the bits of <paramref name="run"/>.</summary>
    private static string CaseOf(string text, int run) =>
        string.Concat(text.Select((c, i) => ((run + 1) >> (i % 8) & 1) == 1 ? char.ToUpperInvariant(c) : c));

    private void Time(string what, Action action)
    {
        action();
        var times = new List<double>();
        for (var i = 0; i < Runs; i++)
        {
            var watch = Stopwatch.StartNew();
            action();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }
        _lines.Add($"{TestLibraryProvider()} {what}: median {times.Order().ElementAt(Runs / 2):0.0} ms");
    }

    private async Task TimeAsync<T>(string what, Func<Task<T>> action)
    {
        await action();
        var times = new List<double>();
        for (var i = 0; i < Runs; i++)
        {
            var watch = Stopwatch.StartNew();
            await action();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }
        _lines.Add($"{TestLibraryProvider()} {what}: median {times.Order().ElementAt(Runs / 2):0.0} ms");
    }

    private static string TestLibraryProvider() =>
        Environment.GetEnvironmentVariable("SFE_TEST_POSTGRES") is { Length: > 0 } ? "PostgreSQL" : "SQLite";
}
