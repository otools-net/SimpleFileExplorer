namespace Otools.Net.Sfe.Core.Sync;

/// <summary>Why a sync run left a file or folder alone.</summary>
public enum SyncProblemKind
{
    /// <summary>Changed at the target since the job wrote it.</summary>
    Conflict,

    /// <summary>Could not be read, compared or written.</summary>
    Failed,

    /// <summary>Nothing to copy (an online document).</summary>
    LeftOut,
}
