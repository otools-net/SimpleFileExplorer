using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.FolderPolicies;

/// <summary>Who a folder rule is for: a group of the library, or one account.</summary>
public sealed record FolderPrincipalRef(int? GroupId, int? UserId)
{
    /// <summary>A rule for the group of that id.</summary>
    public static FolderPrincipalRef Group(int id) => new(id, null);

    /// <summary>A rule for the account of that id.</summary>
    public static FolderPrincipalRef Account(int id) => new(null, id);

    internal bool Owns(FolderRule rule) => rule.GroupId == GroupId && rule.UserId == UserId;
}
