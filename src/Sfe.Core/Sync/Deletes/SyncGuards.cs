using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync.Runs;

namespace Otools.Net.Sfe.Core.Sync.Deletes;

/// <summary>
/// When a mirror run deletes nothing (agents/docs/features/sync-jobs.md): a source folder that could not be read
/// (always); then, unless the run is told to go ahead, a source found empty while the last run saw files (an
/// unmounted disk), more files to delete than the job's count, or more than its share of the target's files.
/// </summary>
public static class SyncGuards
{
    /// <summary>The share of the target's files a mirror run may delete, unless the job sets another.</summary>
    public const int DefaultPercent = 50;

    /// <summary>Below this many files to delete, the share is not looked at (a small target).</summary>
    public const int ShareFrom = 10;

    /// <summary>Why the run's deletes are held, in a sentence; null when they may go ahead.</summary>
    /// <param name="job">The job, with its limits.</param>
    /// <param name="tally">What the run counted.</param>
    /// <param name="allowed">The person running it said to go ahead (all guards but an unread source).</param>
    public static string? Held(SyncJob job, SyncTally tally, bool allowed)
    {
        if (tally.SourceIncomplete)
            return "a folder of the source could not be read, so what it holds is unknown.";
        if (allowed || tally.ToDelete == 0)
            return null;
        if (tally.SourceFiles == 0 && job.LastSourceFiles is > 0 and var before)
            return $"the source has no files while its last run saw {before:N0}: is its disk there?";
        if (job.DeleteLimitCount is { } count && tally.ToDelete > count)
            return $"it would delete {tally.ToDelete:N0} files, over the job's limit of {count:N0}.";
        var percent = job.DeleteLimitPercent ?? DefaultPercent;
        if (tally.ToDelete >= ShareFrom && tally.ToDelete * 100 > percent * tally.TargetFiles)
        {
            return $"it would delete {tally.ToDelete:N0} of the target's {tally.TargetFiles:N0} files, over the "
                + $"job's limit of {percent} %.";
        }
        return null;
    }
}
