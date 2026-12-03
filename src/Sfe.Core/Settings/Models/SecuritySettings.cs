using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Settings.Models;

/// <summary>
/// The editable part of <see cref="SecurityOptions"/>: only the access tokens. The rest (sign-in limits, keys,
/// proxies, links) stays in the configuration.
/// </summary>
public sealed class SecuritySettings
{
    /// <inheritdoc cref="AccessTokenSettings"/>
    public AccessTokenSettings AccessTokens { get; set; } = new();

    /// <summary>The values of <paramref name="options"/>.</summary>
    public static SecuritySettings From(SecurityOptions options) =>
        new() { AccessTokens = AccessTokenSettings.From(options.AccessTokens) };

    /// <summary>Writes these values into <paramref name="options"/>.</summary>
    public void ApplyTo(SecurityOptions options) => AccessTokens.ApplyTo(options.AccessTokens);

    /// <inheritdoc cref="AccessTokenSettings.Errors"/>
    public IEnumerable<(string Key, string Message)> Errors() => AccessTokens.Errors();
}
