using Otools.Net.Sfe.Core.Access.FolderPolicies;

namespace Otools.Net.Sfe.Core.Connections.Rules;

/// <summary>
/// A folder rule of a connection, for one library's group (<paramref name="GroupId"/>) or account
/// (<paramref name="UserId"/>): <paramref name="Level"/> at <paramref name="Path"/> (relative to the connection's
/// root, <see cref="RemotePaths"/>) and below it.
/// </summary>
/// <param name="Id">The rule's id.</param>
/// <param name="Path">The folder, relative to the connection's root.</param>
/// <param name="GroupId">The group the rule is for; null for a rule of an account.</param>
/// <param name="UserId">The account the rule is for; null for a rule of a group.</param>
/// <param name="Level">What the group or account may do there and below.</param>
/// <param name="ItemId">The provider's id of the folder, when known.</param>
public sealed record ConnectionRuleInfo(
    int Id,
    string Path,
    int? GroupId,
    int? UserId,
    FolderLevel Level,
    string? ItemId
);

/// <summary>A folder rule asked for (<see cref="ConnectionRuleService.SetAsync"/>): a group or an account.</summary>
public sealed record ConnectionRuleInput(string? Path, int? GroupId, int? UserId, FolderLevel Level, string? ItemId);

/// <summary>
/// A folder of connection <paramref name="ConnectionId"/> renamed or moved through SFE from
/// <paramref name="Source"/> to <paramref name="Target"/> (both normalised, <see cref="RemotePaths"/>), asked from
/// library <paramref name="TenantId"/>: its rules follow for every library, the keep-access question is that
/// library's. Paths compare by <paramref name="Comparison"/>, the provider's rule for case.
/// </summary>
public sealed record ConnectionMovePlan(
    int ConnectionId,
    int TenantId,
    string Source,
    string Target,
    StringComparison Comparison
);
