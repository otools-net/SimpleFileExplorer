using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// The counts of a scan in words (<see cref="ScanCoordinator.Describe(ScanProgress)"/>), as the task list and the
/// run history show them: counts of zero left out but folders and files.
/// </summary>
[TestClass]
public sealed class ScanDescriptionTests
{
    [TestMethod]
    public void AFinishedScanNamesEachCountAboveZero()
    {
        var progress = new ScanProgress { Relink = new RelinkPassResult(Relinked: 3, Forgotten: 0, Remaining: 1) };
        for (var i = 0; i < 1200; i++)
            progress.AddDirectory();
        for (var i = 0; i < 5; i++)
            progress.AddFile();
        progress.AddQueued(7);
        progress.AddRemoved(2);
        progress.AddError();

        Assert.AreEqual(
            $"{1200:N0} folders scanned, 5 files indexed, 2 removed, 3 moved files relinked, 1 errors",
            ScanCoordinator.Describe(progress)
        );
    }

    [TestMethod]
    public void AScanWithNothingDoneStillNamesFoldersAndFiles()
    {
        Assert.AreEqual("0 folders scanned, 0 files indexed", ScanCoordinator.Describe(new ScanProgress()));
    }

    [TestMethod]
    public void ARunningScanNamesTheFoldersWaiting()
    {
        Assert.AreEqual(
            "4 folders scanned, 9 waiting, 6 files indexed, 1 removed, 2 moved files relinked, 3 errors",
            new ScanCounts(4, 9, 6, 1, 2, 3).Describe()
        );
    }
}
