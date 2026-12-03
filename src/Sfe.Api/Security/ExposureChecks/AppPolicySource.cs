using Microsoft.Extensions.Primitives;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Security.ExposureChecks;

/// <summary>
/// The policy of the app's pages as the server is set now (<see cref="SecurityHeaders.AppPolicyFor"/>): pictures and
/// media load from the app, and from the data server when there is one (<c>Sfe:DataServer</c>, a server setting).
/// Built once and again when the configuration or the server's settings change.
/// </summary>
public sealed class AppPolicySource : IDisposable
{
    private readonly SettingLayers _settings;
    private readonly IDisposable[] _watches;
    private string? _policy;
    private string? _resourcePolicy;

    /// <summary>The policies, made again when the settings or the configuration change.</summary>
    public AppPolicySource(SettingLayers settings, IConfiguration configuration)
    {
        _settings = settings;
        _watches =
        [
            ChangeToken.OnChange(settings.GetChangeToken, Forget),
            ChangeToken.OnChange(configuration.GetReloadToken, Forget),
        ];
    }

    /// <summary>The <c>Content-Security-Policy</c> of the app's pages.</summary>
    public string Current => _policy ??= SecurityHeaders.AppPolicyFor(DataServer());

    /// <summary>
    /// The <c>Cross-Origin-Resource-Policy</c> of the app's answers (<see cref="SecurityHeaders.ResourcePolicyFor"/>).
    /// </summary>
    public string ResourcePolicy => _resourcePolicy ??= SecurityHeaders.ResourcePolicyFor(DataServer());

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var watch in _watches)
            watch.Dispose();
    }

    private string? DataServer() => DataServerUrl.Normalize(_settings.ServerLevel().DataServer);

    private void Forget()
    {
        _policy = null;
        _resourcePolicy = null;
    }
}
