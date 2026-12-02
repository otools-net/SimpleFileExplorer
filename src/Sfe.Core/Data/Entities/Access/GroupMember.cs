namespace Otools.Net.Sfe.Core.Data;

/// <summary>An account in a group, and so in the group's library.</summary>
public sealed class GroupMember
{
    /// <summary>The group.</summary>
    public int GroupId { get; set; }

    /// <summary>The group, when loaded.</summary>
    public UserGroup? Group { get; set; }

    /// <summary>The account.</summary>
    public int UserId { get; set; }

    /// <summary>The account, when loaded.</summary>
    public UserAccount? User { get; set; }
}
