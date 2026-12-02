namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A saved sync job of a library (agents/docs/features/sync-jobs.md): what it copies from where to where, and how its
/// last run went. Places are the library (no connection) or a connection, with a folder path relative to its root.
/// </summary>
public sealed class SyncJob
{
    /// <summary>The job's id.</summary>
    public int Id { get; set; }

    /// <summary>Its name, as its owner gave it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The connection read from (in the accounts' database: no foreign key); null: the library.</summary>
    public int? SourceConnectionId { get; set; }

    /// <summary>The folder copied, relative to the source's root ("" for the root).</summary>
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>The connection written into; null: the library.</summary>
    public int? TargetConnectionId { get; set; }

    /// <summary>The folder it is copied into, relative to the target's root ("" for the root).</summary>
    public string TargetPath { get; set; } = string.Empty;

    /// <summary>What it does at the target: copy, or mirror.</summary>
    public Sync.Jobs.SyncMode Mode { get; set; }

    /// <summary>
    /// The owner's tick for a target without a trash (a connection whose provider has none): what the job replaces
    /// there is gone for good.
    /// </summary>
    public bool ForGoodAllowed { get; set; }

    /// <summary>
    /// Name patterns left out at both sides, one per line (<see cref="Sync.Jobs.SyncExclusions"/>); null: none.
    /// </summary>
    public string? Exclusions { get; set; }

    /// <summary>
    /// A mirror run deletes nothing when it would delete more than this share of the target's files (percent);
    /// null: <see cref="Sync.Deletes.SyncGuards.DefaultPercent"/>.
    /// </summary>
    public int? DeleteLimitPercent { get; set; }

    /// <summary>A mirror run deletes nothing when it would delete more files than this; null: no such limit.</summary>
    public int? DeleteLimitCount { get; set; }

    /// <summary>
    /// The source's files the last run saw, walking it all (null before): a source found empty after files deletes
    /// nothing (an unmounted disk).
    /// </summary>
    public long? LastSourceFiles { get; set; }

    /// <summary>The account that saved it (in the accounts' database: no foreign key).</summary>
    public int OwnerId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Created { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Updated { get; set; }

    /// <summary>When its last run ended (UTC); null before the first.</summary>
    public DateTime? LastRun { get; set; }

    /// <summary>How its last run ended, in a sentence (as the task history says it).</summary>
    public string? LastSummary { get; set; }

    /// <summary>What its runs wrote, file by file.</summary>
    public List<SyncRecord> Records { get; set; } = [];
}
