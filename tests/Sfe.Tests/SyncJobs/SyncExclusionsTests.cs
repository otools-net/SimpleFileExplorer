using Otools.Net.Sfe.Core.Sync.Jobs;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>The name patterns a sync job leaves out: names at any depth, paths from the job's folders.</summary>
[TestClass]
public sealed class SyncExclusionsTests
{
    [TestMethod]
    [DataRow("*.tmp", "a.tmp", true)]
    [DataRow("*.tmp", "Deep/Down/A.TMP", true, DisplayName = "Any depth, case ignored")]
    [DataRow("*.tmp", "a.tmp.jpg", false)]
    [DataRow("Thumbs.db", "Photos/Thumbs.db", true)]
    [DataRow("?.txt", "a.txt", true)]
    [DataRow("?.txt", "ab.txt", false)]
    [DataRow("Cache", "Photos/Cache", true, DisplayName = "A folder's name")]
    [DataRow("Photos/Cache", "Photos/Cache", true)]
    [DataRow("/Photos/Cache", "Photos/Cache", true, DisplayName = "A leading slash dropped")]
    [DataRow("Photos/Cache", "Old/Photos/Cache", false, DisplayName = "A path is from the job's folders")]
    [DataRow("Photos/*", "Photos/a/b.jpg", false, DisplayName = "One star stops at a slash")]
    [DataRow("Photos/**", "Photos/a/b.jpg", true)]
    [DataRow("**/raw/*.cr2", "2024/Trip/raw/IMG_1.CR2", true)]
    [DataRow("a+b(1).[x]", "a+b(1).[x]", true, DisplayName = "Other characters as they are")]
    public void APatternLeavesOutWhatItNames(string pattern, string path, bool excluded) =>
        Assert.AreEqual(excluded, new SyncExclusions([pattern]).Excludes(path));

    [TestMethod]
    public void PatternsAreStoredOnePerLineAndChecked()
    {
        Assert.AreEqual("*.tmp\nCache", SyncExclusions.Join([" *.tmp", "", "Cache "]));
        Assert.IsNull(SyncExclusions.Join([" "]));
        CollectionAssert.AreEqual(new[] { "*.tmp", "Cache" }, SyncExclusions.Split("*.tmp\n\nCache").ToArray());
        Assert.IsTrue(SyncExclusions.Of(null).IsEmpty);
        Assert.IsNull(SyncExclusions.Problem(["*.tmp", "Photos/**"]));
        Assert.IsNotNull(SyncExclusions.Problem(["Photos\\Cache"]));
        Assert.IsNotNull(SyncExclusions.Problem([new string('a', SyncExclusions.MaxPatternLength + 1)]));
    }
}
