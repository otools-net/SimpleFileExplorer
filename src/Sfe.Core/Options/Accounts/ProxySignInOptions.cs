namespace Otools.Net.Sfe.Core.Options.Accounts;

/// <summary>
/// Signing in by a trusted reverse proxy's header (<c>Sfe:ProxySignIn</c>, agents/docs/features/proxy-sign-in.md): a
/// proxy that signs people in itself (Authelia, Authentik's forward auth…) names the person in a request header. Off by
/// default; the header is believed only from a proxy named in <c>Sfe:Security:TrustedProxies</c>. Every value is also a
/// server setting of the System page (<c>proxySignIn.*</c>).
/// </summary>
public sealed class ProxySignInOptions
{
    /// <summary>The longest header name taken.</summary>
    public const int MaxHeaderLength = 100;

    /// <summary>The longest sign-out address taken.</summary>
    public const int MaxAddressLength = 400;

    /// <summary>The user header when none is set: Authelia's, also sent by many others.</summary>
    public const string DefaultUserHeader = "Remote-User";

    /// <summary>A request from a trusted proxy carrying the user header signs that person in.</summary>
    public bool Enabled { get; set; }

    /// <summary>The header naming the person's user name (<c>Remote-User</c>).</summary>
    public string UserHeader { get; set; } = DefaultUserHeader;

    /// <summary>The header with the person's e-mail address (<c>Remote-Email</c>); empty: none.</summary>
    public string? EmailHeader { get; set; }

    /// <summary>The header with the person's full name (<c>Remote-Name</c>); empty: none.</summary>
    public string? NameHeader { get; set; }

    /// <summary>
    /// The header listing the person's groups, separated by commas or <c>|</c> (<c>Remote-Groups</c>): the account's
    /// groups that name one of them (a group's "Directory group") follow it. Empty: groups are left as they are.
    /// </summary>
    public string? GroupsHeader { get; set; }

    /// <summary>
    /// A person whose name is no SFE account's gets one at their first visit. Off: the account must exist (same name).
    /// </summary>
    public bool CreateAccounts { get; set; }

    /// <summary>
    /// Where the browser goes after signing out of SFE, to sign out of the proxy too (its logout page); empty: SFE's
    /// sign-in page, where the proxy signs the person in again.
    /// </summary>
    public string? SignOutAddress { get; set; }

    /// <summary>The header names this sign-in reads, the empty ones left out.</summary>
    public IEnumerable<string> Headers() =>
        new[] { UserHeader, EmailHeader, NameHeader, GroupsHeader }.Where(h => !string.IsNullOrWhiteSpace(h))!;

    /// <summary>An absolute http(s) address without user name or password.</summary>
    public static bool IsWebAddress(string? address) =>
        address is { Length: > 0 and <= MaxAddressLength }
        && Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && string.IsNullOrEmpty(uri.UserInfo);

    /// <summary>
    /// A header name as HTTP allows it (RFC 9110 token characters), not one SFE or the proxies' forwarding use.
    /// </summary>
    public static bool IsHeaderName(string? name) =>
        name is { Length: > 0 and <= MaxHeaderLength }
        && name.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c))
        && !ReservedHeaders.Contains(name);

    /// <summary>
    /// Headers a browser or SFE's own client sends, or proxies use for something else: never a person.
    /// </summary>
    private static readonly HashSet<string> ReservedHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Cookie",
        "Host",
        "X-Forwarded-For",
        "X-Forwarded-Proto",
        "X-Forwarded-Host",
        "X-Forwarded-Prefix",
        "Forwarded",
        "X-SFE-Request",
        "X-SFE-Tenant",
        "User-Agent",
        "Referer",
        "Origin",
    };
}
