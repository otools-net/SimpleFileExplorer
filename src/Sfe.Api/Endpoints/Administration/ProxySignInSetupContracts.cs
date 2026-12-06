namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// Where proxy sign-in stands, and what the administrator's own request showed (the settings themselves are
/// <c>proxySignIn.*</c> of <c>api/settings</c>).
/// </summary>
/// <param name="On">A trusted proxy's header signs people in now.</param>
/// <param name="Problem">Why nobody can sign in that way, in a sentence; null when they can.</param>
/// <param name="TrustedProxies">The proxies believed (`Sfe:Security:TrustedProxies`), as configured.</param>
/// <param name="Broad">Those of them that are whole networks of many computers (wider than /24, or /64).</param>
/// <param name="Peer">The address this request came from, before any forwarding header: the proxy's when there is
/// one.</param>
/// <param name="PeerTrusted">That address is a trusted proxy.</param>
/// <param name="Person">What the headers of this request named, read only from a trusted proxy; null otherwise or when
/// the user header was missing.</param>
public sealed record ProxySignInStatusView(
    bool On,
    string? Problem,
    IReadOnlyList<string> TrustedProxies,
    IReadOnlyList<string> Broad,
    string? Peer,
    bool PeerTrusted,
    ProxyPersonView? Person
);

/// <summary>A person as a trusted proxy's headers name them.</summary>
/// <param name="Name">The user name (the user header).</param>
/// <param name="Email">The address (the e-mail header), when it holds a valid one.</param>
/// <param name="DisplayName">The full name (the name header).</param>
/// <param name="Groups">The groups (the groups header).</param>
public sealed record ProxyPersonView(string Name, string? Email, string? DisplayName, IReadOnlyList<string> Groups);
