using System.Net;
using Microsoft.Extensions.Options;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// Notes, before <c>UseForwardedHeaders</c> replaces the connection's address by the visitor's, whether a WebDAV
/// request came through a trusted proxy (this computer, or <c>Sfe:Security:TrustedProxies</c>): only then may its
/// <c>X-Forwarded-Prefix</c> go in front of the answer's addresses (<see cref="DavHrefs"/>). Nothing else reads the
/// prefix: cookie paths and the app's own addresses stay as they are.
/// </summary>
public sealed class DavPeer(RequestDelegate next, IOptions<ForwardedHeadersOptions> forwarding)
{
    /// <summary>The header a proxy that strips a part of the address names that part with.</summary>
    public const string PrefixHeader = "X-Forwarded-Prefix";

    private static readonly object TrustedKey = new();

    /// <summary>Notes whether the request's proxy is trusted, then hands the request on.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        if (DavPaths.IsDav(context.Request.Path) && context.Request.Headers.ContainsKey(PrefixHeader))
            context.Items[TrustedKey] = IsTrusted(context.Connection.RemoteIpAddress);
        return next(context);
    }

    /// <summary>Whether the request reached the server through a trusted proxy (noted by this middleware).</summary>
    public static bool FromTrustedProxy(HttpContext context) => context.Items[TrustedKey] is true;

    private bool IsTrusted(IPAddress? address)
    {
        if (address is null)
            return false;
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        var options = forwarding.Value;
        return options.KnownProxies.Contains(address)
            || options.KnownIPNetworks.Any(network => network.Contains(address));
    }
}
