namespace Otools.Net.Sfe.Core.Sync;

/// <summary>What a sync run does with one file of the source (or, for a mirror, one item of the target).</summary>
public enum SyncAction
{
    /// <summary>Nothing of that name at the target: copied.</summary>
    Copy,

    /// <summary>Changed at the source since the job wrote it (or not its own and different): replaced.</summary>
    Replace,

    /// <summary>The same file is there already, not written by the job: taken into its record as is.</summary>
    Adopt,

    /// <summary>Neither side changed since the job wrote it.</summary>
    Unchanged,

    /// <summary>Changed at the target since the job wrote it (or a folder in its place): left alone.</summary>
    Conflict,

    /// <summary>At the target, not at the source any more (a mirror): deleted after the walk.</summary>
    Delete,
}
