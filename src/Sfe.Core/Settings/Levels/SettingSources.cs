using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>The values of every level for one library and one user, as stored.</summary>
/// <param name="Environment">The configuration's values (and the code's defaults).</param>
/// <param name="EnvironmentLocks">Patterns of <see cref="SfeOptions.Locked"/>.</param>
/// <param name="Server">The server level's values.</param>
/// <param name="ServerLocks">Patterns the server level locks.</param>
/// <param name="Tenant">The library level's values, and whether each is locked.</param>
/// <param name="User">The user level's values.</param>
public sealed record SettingSources(
    IReadOnlyDictionary<string, JsonNode?> Environment,
    IReadOnlyCollection<string> EnvironmentLocks,
    IReadOnlyDictionary<string, JsonNode?> Server,
    IReadOnlyCollection<string> ServerLocks,
    IReadOnlyDictionary<string, StoredSetting> Tenant,
    IReadOnlyDictionary<string, JsonNode?> User
);
