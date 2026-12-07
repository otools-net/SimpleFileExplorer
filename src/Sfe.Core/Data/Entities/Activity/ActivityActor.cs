namespace Otools.Net.Sfe.Core.Data;

/// <summary>Who did what a line of the activity tells. Stored as its number: never renumber.</summary>
public enum ActivityActor
{
    /// <summary>Nobody: a scan found the items.</summary>
    None = 0,

    /// <summary>An account (<see cref="ActivityEntry.ActorId"/>).</summary>
    Account = 1,

    /// <summary>Someone without an account: a visitor, or a guest of a share link.</summary>
    Visitor = 2,
}
