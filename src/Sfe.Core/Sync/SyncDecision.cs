using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Transfers.Jobs;

namespace Otools.Net.Sfe.Core.Sync;

/// <summary>
/// Compares a source file with what is at the target and with the job's record of what it wrote there
/// (agents/docs/features/sync-jobs.md). Sizes always; content hashes when both have one (of the same kind for the
/// source and the target); dates only when no hash compares, with 2 seconds' slack (FAT).
/// </summary>
public static class SyncDecision
{
    private static readonly TimeSpan DateSlack = TimeSpan.FromSeconds(2);

    /// <summary>What a run does with a file of the source.</summary>
    /// <param name="source">The source's file.</param>
    /// <param name="target">The file of its name at the target; null when there is none.</param>
    /// <param name="record">What the last run wrote for it; null when nothing.</param>
    /// <param name="sameHashes">The source and the target give content hashes of the same kind.</param>
    public static SyncAction Decide(TransferEntry source, TransferEntry? target, SyncRecord? record, bool sameHashes)
    {
        if (target is null)
            return SyncAction.Copy;
        if (target.IsFolder)
            return SyncAction.Conflict;
        if (record is null)
            return Same(source, target, sameHashes) ? SyncAction.Adopt : SyncAction.Replace;
        if (!Matches(target, record.TargetSize, record.TargetModified, record.TargetHash))
            return Same(source, target, sameHashes) ? SyncAction.Adopt : SyncAction.Conflict;
        return Matches(source, record.SourceSize, record.SourceModified, record.SourceHash)
            ? SyncAction.Unchanged
            : SyncAction.Replace;
    }

    /// <summary>
    /// Two files taken as the same one: the same size, and the same hash when both sides give one of the same kind.
    /// Without hashes the size alone decides (dates differ from one place to another).
    /// </summary>
    public static bool Same(TransferEntry source, TransferEntry target, bool sameHashes) =>
        source.Size is { } size
        && target.Size == size
        && (!sameHashes || source.Hash is null || target.Hash is null || HashEquals(source.Hash, target.Hash));

    /// <summary>A file as recorded: its size; its hash when both have one, else its date when both have one.</summary>
    public static bool Matches(TransferEntry file, long size, DateTime? modified, string? hash)
    {
        if (file.Size != size)
            return false;
        if (file.Hash is { Length: > 0 } now && hash is { Length: > 0 })
            return HashEquals(now, hash);
        return file.Modified is not { } date || modified is not { } then || (date - then).Duration() <= DateSlack;
    }

    private static bool HashEquals(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
