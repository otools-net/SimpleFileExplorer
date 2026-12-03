namespace Otools.Net.Sfe.Core.Data;

/// <summary>A right granted to a group, by its id in <see cref="Access.RightSets.RightCatalog"/>.</summary>
public sealed class GroupRight
{
    /// <summary>The group.</summary>
    public int GroupId { get; set; }

    /// <summary>The group, when loaded.</summary>
    public UserGroup? Group { get; set; }

    /// <summary>The right's id.</summary>
    public string Right { get; set; } = string.Empty;
}
