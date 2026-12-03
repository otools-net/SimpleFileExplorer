namespace Otools.Net.Sfe.Core.Access.FolderPolicies;

/// <summary>
/// The level <paramref name="Principal"/> is given at the folder <paramref name="Path"/> (root-relative, as asked:
/// <see cref="FolderRuleService.SetAsync"/> checks it); a null <paramref name="Level"/> removes the rule there.
/// </summary>
public sealed record FolderRuleUpdate(string? Path, FolderPrincipalRef Principal, FolderLevel? Level);
