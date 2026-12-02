using System.Text.Json.Nodes;

namespace Otools.Net.Sfe.Core.Settings.Levels;

/// <summary>A setting of a library as stored.</summary>
/// <param name="Value">Its value, as JSON.</param>
/// <param name="Locked">The library's users cannot change it for themselves.</param>
public sealed record StoredSetting(JsonNode? Value, bool Locked);
