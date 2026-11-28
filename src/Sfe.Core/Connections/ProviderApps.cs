using Microsoft.Extensions.Configuration;
using Otools.Net.Sfe.Core.Connections.Dropbox;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Connections;

/// <summary>
/// The apps of the providers this server knows (<see cref="ProviderApp"/>), one line per provider that has one:
/// settings are static (<see cref="Settings.SettingCatalog"/>), so they are listed here and not found in the services.
/// <c>EveryProviderAppIsListed</c> checks this list against the providers registered.
/// </summary>
public static class ProviderApps
{
    public static IReadOnlyList<ProviderApp> All { get; } = [DropboxProvider.App];

    public static ProviderApp? Find(string kind) =>
        All.FirstOrDefault(app => string.Equals(app.Kind, kind, StringComparison.OrdinalIgnoreCase));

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
