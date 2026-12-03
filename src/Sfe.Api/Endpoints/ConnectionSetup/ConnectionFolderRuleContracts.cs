using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Connections.Rules;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>A folder rule of a connection, as the library's rules are listed (<see cref="FolderRuleView"/>).</summary>
/// <param name="Id">The rule's id.</param>
/// <param name="Path">Folder, relative to the connection's root folder (empty: the root).</param>
/// <param name="GroupId">The group it is for; null for an account's rule.</param>
/// <param name="UserId">The account it is for; null for a group's rule.</param>
/// <param name="Name">The group's or the account's name.</param>
/// <param name="Level">The level it sets there and below.</param>
/// <param name="ItemId">The provider's id of the folder, when known.</param>
public sealed record ConnectionFolderRuleView(
    int Id,
    string Path,
    int? GroupId,
    int? UserId,
    string Name,
    FolderLevel Level,
    string? ItemId
);

/// <summary>Every folder rule of the request's library in a connection: those not listed are removed.</summary>
public sealed record ConnectionFolderRulesInput(IReadOnlyList<ConnectionRuleInput>? Rules);
