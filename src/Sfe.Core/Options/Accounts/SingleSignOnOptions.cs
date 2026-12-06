namespace Otools.Net.Sfe.Core.Options.Accounts;

/// <summary>
/// Signing in with an OpenID Connect provider (<c>Sfe:SingleSignOn</c>, agents/docs/features/single-sign-on.md): one
/// provider for the whole server, off by default. Every value but <see cref="ClientSecret"/> and
/// <see cref="AllowPrivateAddresses"/> is also a server setting of the System page (<c>singleSignOn.*</c>).
/// </summary>
public sealed class SingleSignOnOptions
{
    /// <summary>The longest issuer address taken.</summary>
    public const int MaxIssuerLength = 400;

    /// <summary>The longest client id, scope list, claim or provider name taken.</summary>
    public const int MaxTextLength = 200;

    /// <summary>The scopes asked when none are set.</summary>
    public const string DefaultScopes = "openid profile email";

    /// <summary>The sign-in page offers a button to sign in with the provider.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The provider's name on the sign-in page's button ("Sign in with Authentik"); empty for a generic one.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The provider's issuer address (<c>https://auth.example.com/application/o/sfe/</c>): its discovery document is
    /// <c>{issuer}/.well-known/openid-configuration</c>, and its ID tokens name it.
    /// </summary>
    public string? Issuer { get; set; }

    /// <summary>The client id registered at the provider for SFE.</summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// The client secret, in the configuration only (it wins over the one typed on the System page, kept protected
    /// beside the setup code). None at all: SFE signs in as a public client, with PKCE only.
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>The scopes asked, separated by spaces; <c>openid</c> is always added.</summary>
    public string Scopes { get; set; } = DefaultScopes;

    /// <summary>
    /// The claim listing the groups a person is in at the provider (<c>groups</c>): the account's groups that name one
    /// of them (a group's "Directory group") follow it at each sign-in. Empty: groups are left as they are.
    /// </summary>
    public string? GroupsClaim { get; set; }

    /// <summary>A person without an SFE account gets one at their first sign-in.</summary>
    public bool CreateAccounts { get; set; }

    /// <summary>
    /// A person signing in for the first time is linked to the one SFE account having the same confirmed e-mail
    /// address, when the provider says the address is verified. Never a server administrator.
    /// </summary>
    public bool LinkByEmail { get; set; }

    /// <summary>
    /// The provider may be on this computer or its network (loopback, private and link-local addresses). Only in the
    /// configuration, as <c>Sfe:Connections:AllowPrivateAddresses</c>: it decides what the server may be made to
    /// contact.
    /// </summary>
    public bool AllowPrivateAddresses { get; set; }

    /// <summary>The issuer, trimmed, without its final <c>/</c>; null when none is set.</summary>
    public string? IssuerBase => string.IsNullOrWhiteSpace(Issuer) ? null : Issuer.Trim().TrimEnd('/');

    /// <summary>What is missing for anyone to sign in with the provider, in a sentence; null when nothing is.</summary>
    /// <param name="publicAddress">The server's public address (<see cref="SfeOptions.PublicAddress"/>).</param>
    public string? Problem(string? publicAddress)
    {
        if (!IsHttpsAddress(Issuer))
            return "No issuer address (https) is set for single sign-on.";
        if (string.IsNullOrWhiteSpace(ClientId))
            return "No client id is set for single sign-on.";
        return Mail.PublicAddresses.IsAddress(publicAddress)
            ? null
            : "The server's public address is not set (System › Start-up): the provider needs it to send people back.";
    }

    /// <summary>An absolute https address without user, query or fragment.</summary>
    public static bool IsHttpsAddress(string? address) =>
        address is { Length: > 0 and <= MaxIssuerLength }
        && Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);
}
