namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>What a sync run did with the source's files (<see cref="SyncProgress"/>).</summary>
/// <param name="Copied">New at the target.</param>
/// <param name="Replaced">Changed at the source, written again (the target's old file to its trash).</param>
/// <param name="Adopted">Already there, the same, recorded as the job's.</param>
/// <param name="Unchanged">Neither side changed since the job wrote them.</param>
/// <param name="Conflicts">Changed at the target since the job wrote them: left alone.</param>
/// <param name="Failed">Could not be read, compared or written (folders too).</param>
/// <param name="LeftOut">Nothing to copy (online documents).</param>
/// <param name="Deleted">
/// Files deleted at the target (a mirror), those of folders deleted included; to delete, in a dry run.
/// </param>
/// <param name="Excluded">Files and folders of the source left out by the job's patterns.</param>
/// <param name="Problems">The first problems, with their paths (relative to the job's folders).</param>
public sealed record SyncCounts(
    int Copied,
    int Replaced,
    int Adopted,
    int Unchanged,
    int Conflicts,
    int Failed,
    int LeftOut,
    long Deleted,
    int Excluded,
    IReadOnlyList<SyncProblem> Problems
);
