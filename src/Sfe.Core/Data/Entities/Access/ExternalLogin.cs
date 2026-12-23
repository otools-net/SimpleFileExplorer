namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// An account of a sign-in provider linked to an SFE account (agents/docs/features/single-sign-on.md): the provider's
/// person (issuer and subject) signs in as <see cref="UserId"/>. Made when the account is created or linked at a first
/// sign-in; removed with the account.
/// </summary>
public sealed class ExternalLogin
{
    /// <summary>The <see cref="Source"/> of OpenID Connect providers.</summary>
    public const string OpenIdSource = "oidc";

    /// <summary>
    /// The <see cref="Source"/> of a trusted proxy's header (agents/docs/features/proxy-sign-in.md), also its
    /// <see cref="Issuer"/>: the person's <see cref="Subject"/> is their name at the proxy, in lower case.
    /// </summary>
    public const string ProxySource = "proxy";

    /// <summary>The longest subject taken (OpenID Connect Core: 255 ASCII characters).</summary>
    public const int MaxSubjectLength = 255;

    /// <inheritdoc/>
    public int Id { get; set; }

    /// <summary>The SFE account it signs in as.</summary>
    public int UserId { get; set; }

    /// <summary>The kind of provider: <see cref="OpenIdSource"/> or <see cref="ProxySource"/>.</summary>
    public string Source { get; set; } = OpenIdSource;

    /// <summary>
    /// SHA-256 of the issuer and the subject (hex, lower case): unique, and compared by bytes on every database
    /// (subjects are case-sensitive).
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The provider's issuer, as its ID tokens name it.</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>The provider's id of the person (<c>sub</c>).</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>When it was linked.</summary>
    public DateTime Created { get; set; }

    /// <summary>When it last signed in; null: not since it was linked.</summary>
    public DateTime? LastUsed { get; set; }
}
