namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>How the removal of a duplicate went (<see cref="DuplicateRemoval"/>).</summary>
public enum DuplicateRemovalStatus
{
    /// <summary>The copy was removed, its tags given to the one kept.</summary>
    Removed,

    /// <summary>Removing copies is off on this server.</summary>
    Disabled,

    /// <summary>A path is not a file of the library, both lead to the same file, or the files differ.</summary>
    Invalid,

    /// <summary>Nothing removed: a scan runs over the folder, or the files could not be read or moved.</summary>
    Failed,
}
