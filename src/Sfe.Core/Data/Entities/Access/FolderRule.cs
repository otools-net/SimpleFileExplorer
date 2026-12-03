using Otools.Net.Sfe.Core.Access.FolderPolicies;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// What a group of a library, or one account, may do in a folder and below it (<see cref="FolderPolicy"/>): the
/// nearest rule above a path wins for each of them. Kept by path, like quick links: a rule whose folder went away
/// stays until it is removed or re-pointed (<see cref="FolderRuleService"/>).
/// </summary>
public sealed class FolderRule
{
    /// <summary>The rule's id.</summary>
    public int Id { get; set; }

    /// <summary>The library the folder is in.</summary>
    public int TenantId { get; set; }

    /// <summary>Relative to the library root, '/' separated; empty for the root itself.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The group the rule is for; null for a rule of an account (<see cref="UserId"/>).</summary>
    public int? GroupId { get; set; }

    /// <summary>The group, when loaded.</summary>
    public UserGroup? Group { get; set; }

    /// <summary>The account the rule is for; null for a rule of a group (<see cref="GroupId"/>).</summary>
    public int? UserId { get; set; }

    /// <summary>What the group or account may do in the folder.</summary>
    public FolderLevel Level { get; set; }

    /// <summary>When the rule was set.</summary>
    public DateTime Created { get; set; }

    /// <summary>The account that set the rule; null when it is gone, or for rules made by the server itself.</summary>
    public int? CreatedById { get; set; }
}
