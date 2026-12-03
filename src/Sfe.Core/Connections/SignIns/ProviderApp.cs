namespace Otools.Net.Sfe.Core.Connections.SignIns;

/// <summary>
/// The app whoever runs the server registers at a provider (Dropbox's app at its App Console), as the provider
/// declares it: the settings typed for it and whether it has a secret. Generic code builds the settings, the
/// configuration keys and the setup page from it (<see cref="ProviderApps"/>); a provider asking nothing of whoever
/// runs the server (an address typed by each person) has none.
/// </summary>
/// <param name="Kind">The provider's <see cref="IConnectionProvider.Kind"/>.</param>
/// <param name="Fields">Its settings, server-level: <c>connections.&lt;kind&gt;.&lt;id&gt;</c>, and in the
/// configuration <c>Sfe:Connections:&lt;Kind&gt;:&lt;Id&gt;</c>.</param>
/// <param name="Secret">The id of its secret, never a setting: typed on the setup page (<see cref="ProviderSecrets"/>)
/// or set in the configuration (<c>Sfe:Connections:&lt;Kind&gt;:&lt;Secret&gt;</c>), which wins; null without
/// one.</param>
/// <param name="SecretRequired">Signing in needs the secret (Google Drive); without it the kind is not offered.
/// Dropbox signs in without one (PKCE).</param>
public sealed record ProviderApp(
    string Kind,
    IReadOnlyList<ProviderAppField> Fields,
    string? Secret,
    bool SecretRequired = false
)
{
    /// <summary>The setting key of <paramref name="field"/> (<c>connections.dropbox.appKey</c>).</summary>
    public string SettingKey(ProviderAppField field) => $"connections.{Kind}.{field.Id}";
}
