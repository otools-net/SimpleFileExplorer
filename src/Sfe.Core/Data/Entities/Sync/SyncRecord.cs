namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What a sync job wrote at its target for one file (agents/docs/features/sync-jobs.md): the source file as it was
/// read, the target file as it was written. The next run compares the source with the first (changed since?) and the
/// target with the second (changed there since?), since dates are unreliable from one place to another.
/// </summary>
public sealed class SyncRecord
{
    /// <summary>The row's id.</summary>
    public long Id { get; set; }

    /// <summary>The sync job.</summary>
    public int JobId { get; set; }

    /// <summary>The sync job.</summary>
    public SyncJob? Job { get; set; }

    /// <summary>The file's folder, relative to the job's folders (the same on both sides; "" for their root).</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>The file's name, as the source spells it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The source file's size in bytes, as it was read.</summary>
    public long SourceSize { get; set; }

    /// <summary>UTC; null when the source keeps none.</summary>
    public DateTime? SourceModified { get; set; }

    /// <summary>The source's content hash (of its own kind); null when it gives none.</summary>
    public string? SourceHash { get; set; }

    /// <summary>The target file's size in bytes, as it was written.</summary>
    public long TargetSize { get; set; }

    /// <summary>UTC; null when the target keeps none.</summary>
    public DateTime? TargetModified { get; set; }

    /// <summary>The target's content hash (of its own kind); null when it gives none.</summary>
    public string? TargetHash { get; set; }
}
