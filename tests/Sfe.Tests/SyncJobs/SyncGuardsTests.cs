using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync.Deletes;
using Otools.Net.Sfe.Core.Sync.Runs;

namespace Otools.Net.Sfe.Tests.SyncJobs;

/// <summary>When a mirror run's deletes are held, and when telling it to go ahead lets them pass.</summary>
[TestClass]
public sealed class SyncGuardsTests
{
    [TestMethod]
    public void AnUnreadSourceFolderAlwaysHoldsTheDeletes()
    {
        var tally = new SyncTally(SourceFiles: 10, TargetFiles: 10, ToDelete: 1, SourceIncomplete: true);

        StringAssert.Contains(SyncGuards.Held(new SyncJob(), tally, allowed: true), "could not be read");
    }

    [TestMethod]
    public void ASourceFoundEmptyAfterFilesHoldsTheDeletesUnlessAllowed()
    {
        var job = new SyncJob { LastSourceFiles = 3 };
        var tally = new SyncTally(0, 3, 3, false);

        StringAssert.Contains(SyncGuards.Held(job, tally, allowed: false), "last run saw 3");
        Assert.IsNull(SyncGuards.Held(job, tally, allowed: true));
        Assert.IsNull(SyncGuards.Held(new SyncJob(), tally, allowed: false), "No run before: nothing to compare");
    }

    [TestMethod]
    public void TheShareCountsFromTenFilesAndTheCountAlways()
    {
        var job = new SyncJob();

        Assert.IsNull(SyncGuards.Held(job, new SyncTally(1, 10, 9, false), false), "Fewer than ten");
        Assert.IsNull(SyncGuards.Held(job, new SyncTally(1, 20, 10, false), false), "Half is not over half");
        StringAssert.Contains(
            SyncGuards.Held(job, new SyncTally(1, 19, 10, false), false),
            "over the job's limit of 50 %"
        );
        var strict = new SyncJob { DeleteLimitPercent = 10, DeleteLimitCount = 2 };
        StringAssert.Contains(SyncGuards.Held(strict, new SyncTally(1, 100, 3, false), false), "limit of 2.");
        Assert.IsNull(SyncGuards.Held(strict, new SyncTally(0, 0, 0, false), false), "Nothing to delete");
    }
}
