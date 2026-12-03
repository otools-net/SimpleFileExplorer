using Otools.Net.Sfe.Core.Sync.Deletes;

namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>What a sync job does at its target (agents/docs/features/sync-jobs.md).</summary>
public enum SyncMode
{
    /// <summary>New and changed files copied; nothing deleted at the target.</summary>
    Copy,

    /// <summary>
    /// As <see cref="Copy"/>, and what the source no longer has deleted at the target after the walk (to its trash),
    /// when the job's guards let it (<see cref="SyncGuards"/>).
    /// </summary>
    Mirror,
}
