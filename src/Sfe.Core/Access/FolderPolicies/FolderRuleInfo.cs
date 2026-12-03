namespace Otools.Net.Sfe.Core.Access.FolderPolicies;

/// <summary>A folder rule: what one group or account may do in a folder and below.</summary>
/// <param name="Id">The rule.</param>
/// <param name="Path">The folder, root-relative.</param>
/// <param name="Principal">The group or account it is for.</param>
/// <param name="Level">What it may do there.</param>
/// <param name="Created">When the rule was made.</param>
/// <param name="CreatedById">The account that made it; null when unknown.</param>
public sealed record FolderRuleInfo(
    int Id,
    string Path,
    FolderPrincipalRef Principal,
    FolderLevel Level,
    DateTime Created,
    int? CreatedById
);
