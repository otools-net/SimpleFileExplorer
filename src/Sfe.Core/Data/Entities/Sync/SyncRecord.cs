namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What a sync job wrote at its target for one file (agents/docs/features/sync-jobs.md): the source file as it was
/// read, the target file as it was written. The next run compares the source with the first (changed since?) and the
/// target with the second (changed there since?), since dates are unreliable from one place to another.
/// </summary>
public sealed class SyncRecord
{
    public long Id { get; set; }

    public int JobId { get; set; }
    public SyncJob? Job { get; set; }

    /// <summary>The file's folder, relative to the job's folders (the same on both sides; "" for their root).</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>The file's name, as the source spells it.</summary>
    public string Name { get; set; } = string.Empty;

    public long SourceSize { get; set; }

    /// <summary>UTC; null when the source keeps none.</summary>
    public DateTime? SourceModified { get; set; }

    /// <summary>The source's content hash (of its own kind); null when it gives none.</summary>
    public string? SourceHash { get; set; }

    public long TargetSize { get; set; }

    /// <summary>UTC; null when the target keeps none.</summary>
    public DateTime? TargetModified { get; set; }

    /// <summary>The target's content hash (of its own kind); null when it gives none.</summary>
    public string? TargetHash { get; set; }
}
