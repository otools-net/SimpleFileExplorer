namespace Otools.Net.Sfe.Core.Access.FolderPolicies;

/// <summary>
/// A folder of a library renamed or moved from <paramref name="From"/> to <paramref name="To"/> (root-relative, as
/// asked: <see cref="FolderRuleService"/> checks them), for its folder rules to follow it.
/// </summary>
public sealed record FolderMove(string? From, string? To);
