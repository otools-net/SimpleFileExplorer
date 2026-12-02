using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>
/// The editable part of <see cref="ConnectionOptions"/>: server settings, for its administrators.
/// <see cref="ConnectionOptions.AllowPrivateAddresses"/> stays in the configuration.
/// </summary>
public sealed partial class ConnectionSettings
{
    private static readonly string[] KnownLevels =
    [
        ConnectionOptions.AccountLevel,
        ConnectionOptions.LibraryLevel,
        ConnectionOptions.ServerLevel,
    ];

    /// <inheritdoc cref="ConnectionOptions.Enabled"/>
    public bool Enabled { get; set; }

    /// <inheritdoc cref="ConnectionOptions.Providers"/>
    public List<string> Providers { get; set; } = [];

    /// <inheritdoc cref="ConnectionOptions.Levels"/>
    public List<string> Levels { get; set; } = [];

    /// <inheritdoc cref="ConnectionCacheSettings"/>
    public ConnectionCacheSettings Cache { get; set; } = new();

    /// <summary>
    /// The settings of the providers' apps (<see cref="ProviderApps"/>), one object per kind beside the other
    /// properties: <c>"dropbox": { "appKey": … }</c>, so <c>connections.dropbox.appKey</c>, the key of before the
    /// apps were generic. Every declared field is there (null when not set), so that the catalog and the levels know
    /// it; a kind or field not declared is dropped by <see cref="Normalize"/>. A dictionary of
    /// <see cref="JsonElement"/>: a <c>JsonObject</c> here is written as invalid JSON.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Apps { get; set; } = AppsOf(_ => null);

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static ConnectionSettings From(ConnectionOptions options) =>
        new()
        {
            Enabled = options.Enabled,
            Providers = [.. options.Providers],
            Levels = [.. options.Levels],
            Cache = ConnectionCacheSettings.From(options.Cache),
            Apps = AppsOf(key => options.AppValue(key.Kind, key.Id)),
        };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(ConnectionOptions options)
    {
        options.Enabled = Enabled;
        options.Providers = [.. Providers];
        options.Levels = [.. Levels];
        foreach (var app in ProviderApps.All)
        {
            foreach (var field in app.Fields)
                options.SetAppValue(app.Kind, field.Id, AppValue(app.Kind, field.Id));
        }
        Cache.ApplyTo(options.Cache);
    }

    /// <summary>A setting of a provider's app (<c>connections.dropbox.appKey</c>); null when not set.</summary>
    public string? AppValue(string kind, string id) =>
        Apps.TryGetValue(kind, out var app)
        && app.ValueKind == JsonValueKind.Object
        && app.TryGetProperty(id, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Lower case, trimmed, each word once; the apps' values trimmed, those not declared dropped.</summary>
    public void Normalize()
    {
        Providers = Words(Providers);
        Levels = Words(Levels);
        Apps = AppsOf(key => AppValue(key.Kind, key.Id) is { } value && value.Trim() is { Length: > 0 } t ? t : null);
    }

    /// <summary>What is wrong with the values, by setting key; nothing when they are fine.</summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        if (Providers.Any(kind => !KindName().IsMatch(kind)))
        {
            yield return (
                "connections.providers",
                "A kind of connection is a short word of lowercase letters, digits and “-” (dropbox)."
            );
        }
        if (Levels.Except(KnownLevels).Any())
            yield return ("connections.levels", $"The levels are: {string.Join(", ", KnownLevels)}.");
        foreach (var app in ProviderApps.All)
        {
            foreach (var field in app.Fields)
            {
                if (AppValue(app.Kind, field.Id) is { } value && !field.Accepts(value))
                    yield return (app.SettingKey(field), field.Error);
            }
        }
        foreach (var error in Cache.Errors())
            yield return error;
    }

    /// <summary>Every declared field of every app, with the value <paramref name="valueOf"/> gives it.</summary>
    private static Dictionary<string, JsonElement> AppsOf(Func<(string Kind, string Id), string?> valueOf) =>
        ProviderApps.All.ToDictionary(
            app => app.Kind,
            app =>
                JsonSerializer.SerializeToElement(
                    app.Fields.ToDictionary(field => field.Id, field => valueOf((app.Kind, field.Id)))
                ),
            StringComparer.Ordinal
        );

    private static List<string> Words(IEnumerable<string>? words) =>
        [
            .. (words ?? [])
                .Select(word => word?.Trim().ToLowerInvariant() ?? string.Empty)
                .Where(word => word.Length > 0)
                .Distinct(StringComparer.Ordinal),
        ];

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,31}$")]
    private static partial Regex KindName();
}
