using Microsoft.Extensions.Configuration;
using Otools.Net.Sfe.Core.Connections.Dropbox;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.SignIns;

/// <summary>
/// The apps of the providers this server knows (<see cref="ProviderApp"/>), one line per provider that has one:
/// settings are static (<see cref="Settings.SettingCatalog"/>), so they are listed here and not found in the services.
/// <c>EveryProviderAppIsListed</c> checks this list against the providers registered.
/// </summary>
public static class ProviderApps
{
    /// <summary>The app of every provider that needs one.</summary>
    public static IReadOnlyList<ProviderApp> All { get; } = [DropboxProvider.App, GoogleDriveProvider.App];

    /// <summary>The app of a kind, whatever the case; null for a kind that needs none.</summary>
    public static ProviderApp? Find(string kind) =>
        All.FirstOrDefault(app => string.Equals(app.Kind, kind, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What is wrong with app settings typed for <paramref name="kind"/> (a request making a connection), by
    /// <c>app.&lt;id&gt;</c>: a kind without an app, a field it doesn't declare, a value its pattern refuses. Empty
    /// values are left to the provider (not set up: not offered).
    /// </summary>
    public static Dictionary<string, string[]> Errors(string kind, IReadOnlyDictionary<string, string> values)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (Find(kind) is not { } app)
        {
            errors["app"] = ["This kind of connection has no app to set up."];
            return errors;
        }
        foreach (var (id, value) in values)
        {
            var field = app.Fields.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
            if (field is null)
                errors[$"app.{id}"] = ["Not a setting of this kind's app."];
            else if (value.Trim() is { Length: > 0 } typed && !field.Accepts(typed))
                errors[$"app.{field.Id}"] = [field.Error];
        }
        return errors;
    }

    /// <summary>
    /// Reads each app's values from <paramref name="connections"/> (<c>Sfe:Connections</c>) into
    /// <paramref name="options"/>: <c>Sfe:Connections:Dropbox:AppKey</c>, as before the apps were generic. The
    /// configuration binder doesn't (the values are not properties); every place binding <see cref="SfeOptions"/>
    /// from the configuration calls this after.
    /// </summary>
    public static void Read(IConfigurationSection connections, ConnectionOptions options)
    {
        foreach (var app in All)
        {
            var section = connections.GetSection(app.Kind);
            foreach (var id in app.Fields.Select(field => field.Id).Append(app.Secret).OfType<string>())
            {
                if (section[id] is { } value)
                    options.SetAppValue(app.Kind, id, value);
            }
        }
    }

    /// <inheritdoc cref="Read(IConfigurationSection, ConnectionOptions)"/>
    public static void Read(IConfiguration configuration, SfeOptions options) =>
        Read(
            configuration.GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.Connections)}"),
            options.Connections
        );
}
