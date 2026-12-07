namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// One line of a space's activity (agents/docs/features/activity.md): what someone did to items of one folder, events
/// of the same kind by the same person in the same folder grouped while they come close together ("Ana added 120
/// files to Photos/2026"). Kept apart from the server's log; bounded by age and count.
/// </summary>
public sealed class ActivityEntry
{
    /// <summary>The most item names kept on a line.</summary>
    public const int MaxNames = 5;

    /// <summary>The longest <see cref="Detail"/> kept.</summary>
    public const int MaxDetailLength = 260;

    /// <summary>Its number, which also orders lines of the same time.</summary>
    public long Id { get; set; }

    /// <summary>What was done.</summary>
    public ActivityKind Kind { get; set; }

    /// <summary>
    /// The full path of the folder the items are in now (where they were, for a delete): the folder whose visibility
    /// decides who sees the line, and which follows the folder when SFE renames or moves it.
    /// </summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>The full path of the folder the items came from (moves and copies); null otherwise.</summary>
    public string? FromFolder { get; set; }

    /// <summary>Who did it: an account, a visitor without one, or nobody (a scan).</summary>
    public ActivityActor Actor { get; set; }

    /// <summary>
    /// The account (an id of the accounts' database: no foreign key); its name is read at each answer, so a renamed
    /// account shows its new name and a deleted one none.
    /// </summary>
    public int? ActorId { get; set; }

    /// <summary>How many items the line tells of.</summary>
    public int Count { get; set; }

    /// <summary>The items are folders (a line tells of files or of folders, never both).</summary>
    public bool Folders { get; set; }

    /// <summary>The names of the first few items (at most <see cref="MaxNames"/>), as a JSON array.</summary>
    public string? Names { get; set; }

    /// <summary>The tag given (<see cref="ActivityKind.Tagged"/>), or the old name of one item renamed.</summary>
    public string? Detail { get; set; }

    /// <summary>When it was last added to (UTC, whole milliseconds).</summary>
    public DateTime At { get; set; }
}
