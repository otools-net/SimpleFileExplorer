namespace Otools.Net.Sfe.Core.Connections.Outbound;

/// <summary>
/// Where a provider's calls may go (<see cref="OutboundPolicy"/>).
/// </summary>
/// <param name="Hosts">
/// The only hosts called: a name (<c>api.example.com</c>) or every name under one (<c>*.example.com</c>). Empty for
/// a provider whose address a person types: any host, checked by <paramref name="PrivateAddresses"/>.
/// </param>
/// <param name="PrivateAddresses">
/// Addresses of this computer and its network may be called (loopback, private, link-local). Only read without
/// <paramref name="Hosts"/>: fixed hosts are the provider's own.
/// </param>
/// <param name="TypedHosts">
/// Without <paramref name="Hosts"/>: the names a typed address may name (<c>Sfe:Connections:AllowedHosts</c>, same
/// forms); null or empty for any.
/// </param>
/// <param name="Http">
/// Plain http is allowed too (webhooks where the server may call its own network: a receiver there often has no
/// certificate); https only otherwise.
/// </param>
public sealed record OutboundRule(
    IReadOnlyList<string> Hosts,
    bool PrivateAddresses = false,
    IReadOnlyList<string>? TypedHosts = null,
    bool Http = false
)
{
    /// <summary>The rule lets a call to <paramref name="address"/> start: https, and a host of the list.</summary>
    public bool Allows(Uri address) =>
        address.IsAbsoluteUri
        && (address.Scheme == Uri.UriSchemeHttps || (Http && address.Scheme == Uri.UriSchemeHttp))
        && (
            Hosts.Count > 0
                ? Hosts.Any(pattern => Matches(pattern, address.IdnHost))
                : AllowsTyped(TypedHosts, address.IdnHost)
        );

    /// <summary>
    /// Whether a host a person typed is one the server's administrators allow (<paramref name="allowed"/>: names or
    /// <c>*.name</c>; null or empty: any). For SFTP and FTP, which don't go through an HTTP client.
    /// </summary>
    public static bool AllowsTyped(IReadOnlyList<string>? allowed, string host) =>
        allowed is not { Count: > 0 } || allowed.Any(pattern => Matches(pattern.Trim(), host.Trim().TrimEnd('.')));

    private static bool Matches(string pattern, string host) =>
        pattern.StartsWith("*.", StringComparison.Ordinal)
            ? host.EndsWith(pattern[1..], StringComparison.OrdinalIgnoreCase) && host.Length > pattern.Length - 1
            : string.Equals(pattern, host, StringComparison.OrdinalIgnoreCase);
}
