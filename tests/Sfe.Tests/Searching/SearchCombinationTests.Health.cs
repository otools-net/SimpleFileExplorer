using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The library's health (<c>health:</c>): temporary files by their names, unreadable media, content that isn't what its
/// extension says; negatable and combined like any filter.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("health:broken", Episode10)]
    [DataRow("HEALTH:Broken", Episode10)]
    [DataRow("health:badext", MediaFiles)]
    [DataRow("health:badext -health:broken", Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow("health:badext e:mkv, health:broken", Episode2 + "|" + Episode10)]
    [DataRow("health:temp", "")]
    [DataRow("health:name", "")]
    public Task FindsTheLibrarysHealthTerms(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task MalformedHealthTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        CollectionAssert.AreEquivalent(all, await SearchPathsAsync("health:good"), "Ignored, not searched as a word");
        CollectionAssert.AreEquivalent(all, await SearchPathsAsync("-health:"), "Ignored, not searched as a word");
    }

    [TestMethod]
    public async Task FindsTemporaryAndJunkFilesByTheirNames()
    {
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
        await _services
            .Get<DirectoryIndexer>()
            .IndexAsync(_library.FullPath("Junk"), true, new ScanProgress(), TestContext.CancellationToken);

        CollectionAssert.AreEquivalent(junk, await SearchPathsAsync("health:temp"));
        CollectionAssert.AreEquivalent(kept, await SearchPathsAsync("-health:temp", "Junk"));
    }
}
