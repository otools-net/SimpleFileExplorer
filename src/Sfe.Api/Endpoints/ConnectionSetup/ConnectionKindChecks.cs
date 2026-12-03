using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>
/// The kinds a save of <c>connections.providers</c> may add: those the server knows (<see cref="ConnectionProviders"/>,
/// of the whole server, which the settings of a library don't see). A kind already saved stays even when unknown (a
/// provider of a later version, a name in the configuration): refused, it would block every save of the setting.
/// </summary>
public static class ConnectionKindChecks
{
    /// <summary>The setting's key.</summary>
    public const string Key = "connections.providers";

    /// <summary>The error about the kinds of a full save, or null.</summary>
    public static Dictionary<string, string[]>? Errors(
        ConnectionProviders providers,
        IEnumerable<string>? submitted,
        SettingsService settings
    ) => Errors(providers, submitted ?? [], settings.Get().Values.Connections.Providers);

    /// <summary>The error about the kinds of a save of changes (when they name the setting), or null.</summary>
    public static Dictionary<string, string[]>? Errors(
        ConnectionProviders providers,
        SettingChanges changes,
        SettingsService settings
    ) =>
        changes.Values?.TryGetValue(Key, out var value) == true && value is JsonArray kinds
            ? Errors(
                providers,
                kinds
                    .Select(kind => kind is JsonValue v && v.TryGetValue(out string? text) ? text : null)
                    .OfType<string>(),
                settings
            )
            : null;

    private static Dictionary<string, string[]>? Errors(
        ConnectionProviders providers,
        IEnumerable<string> submitted,
        IEnumerable<string> saved
    )
    {
        var kept = saved.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = submitted
            .Select(kind => kind.Trim())
            .Where(kind => kind.Length > 0 && !kept.Contains(kind) && providers.Find(kind) is null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (unknown.Count == 0)
            return null;
        var known = string.Join(", ", providers.All.Select(p => p.Kind).Order(StringComparer.Ordinal));
        return new()
        {
            [Key] =
            [
                $"This server doesn't know {string.Join(", ", unknown.Select(k => $"“{k}”"))}. Its kinds: {known}.",
            ],
        };
    }
}
