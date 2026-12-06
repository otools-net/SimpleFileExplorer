using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// How <see cref="SingleSignOnAccounts"/> finds the account of a person signed in elsewhere: by an OpenID Connect
/// provider (linking by verified address allowed) or by a trusted proxy's header (linking by name; never a server
/// administrator).
/// </summary>
/// <param name="Source">
/// <see cref="ExternalLogin.OpenIdSource"/> or <see cref="ExternalLogin.ProxySource"/>: the links' and new accounts'.
/// </param>
/// <param name="CreateAccounts">A person without an account gets one.</param>
/// <param name="LinkByEmail">A person seen for the first time is linked by their verified, confirmed address.</param>
/// <param name="FollowGroups">The account's mapped groups follow the person's groups.</param>
public sealed record SignInRules(string Source, bool CreateAccounts, bool LinkByEmail, bool FollowGroups)
{
    /// <summary>
    /// A proxy's person: linked to the account of the same name at the first visit, and never signed in as a server
    /// administrator (agents/docs/features/proxy-sign-in.md).
    /// </summary>
    public bool IsProxy => Source == ExternalLogin.ProxySource;

    /// <summary>The way in, as the security lines name it.</summary>
    public string Way => IsProxy ? "Proxy sign-in" : "Single sign-on";

    /// <summary>The rules of the OpenID Connect provider's settings.</summary>
    public static SignInRules Of(SingleSignOnOptions options) =>
        new(
            ExternalLogin.OpenIdSource,
            options.CreateAccounts,
            options.LinkByEmail,
            !string.IsNullOrEmpty(options.GroupsClaim)
        );

    /// <summary>The rules of the proxy sign-in's settings.</summary>
    public static SignInRules Of(ProxySignInOptions options) =>
        new(ExternalLogin.ProxySource, options.CreateAccounts, false, !string.IsNullOrEmpty(options.GroupsHeader));
}
