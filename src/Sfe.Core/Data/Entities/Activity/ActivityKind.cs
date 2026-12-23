namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What a line of the activity tells (<see cref="ActivityEntry"/>). Stored as its number: never renumber.
/// </summary>
public enum ActivityKind
{
    /// <summary>New items: uploaded, made, extracted, written over the network drive, or found by a scan.</summary>
    Added = 1,

    /// <summary>Moved into the folder from another.</summary>
    Moved = 2,

    /// <summary>Copied into the folder from another.</summary>
    Copied = 3,

    /// <summary>Renamed in the folder.</summary>
    Renamed = 4,

    /// <summary>Deleted from the folder, to the trash or for good.</summary>
    Deleted = 5,

    /// <summary>Put back from the trash into the folder.</summary>
    Restored = 6,

    /// <summary>Given a tag (<see cref="ActivityEntry.Detail"/>).</summary>
    Tagged = 7,
}
