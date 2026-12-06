using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Security.ProxyHeaders;

/// <summary>
/// The proxies whose sign-in header is believed (agents/docs/features/proxy-sign-in.md): exactly those named in
/// <c>Sfe:Security:TrustedProxies</c>, read at start as the forwarding headers' are. Unlike the forwarding headers,
/// this computer's own addresses are not trusted unless named: any program on it could send the header.
/// </summary>
public sealed class TrustedPeers
{
    /// <summary>An IPv4 network wider than this is broad: every computer of a home network, or more.</summary>
    public const int NarrowIPv4Prefix = 24;

    /// <summary>An IPv6 network wider than this is broad (a /64 is a whole home network).</summary>
    public const int NarrowIPv6Prefix = 64;

    private readonly List<IPAddress> _addresses = [];
    private readonly List<System.Net.IPNetwork> _networks = [];

    /// <summary>Reads the trusted proxies of the configuration (checked at start by the forwarding headers).</summary>
    public TrustedPeers(IOptions<SecurityOptions> security)
    {
        foreach (var proxy in security.Value.TrustedProxies.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (System.Net.IPNetwork.TryParse(proxy.Trim(), out var network))
                _networks.Add(network);
            else if (IPAddress.TryParse(proxy.Trim(), out var address))
                _addresses.Add(Plain(address));
        }
    }

    /// <summary>No proxy is named: the header is never believed.</summary>
    public bool IsEmpty => _addresses.Count == 0 && _networks.Count == 0;

    /// <summary>The networks named that hold many computers (wider than /24, or /64 in IPv6).</summary>
    public IReadOnlyList<string> Broad() =>
        _networks
            .Where(n =>
                n.BaseAddress.AddressFamily == AddressFamily.InterNetwork
                    ? n.PrefixLength < NarrowIPv4Prefix
                    : n.PrefixLength < NarrowIPv6Prefix
            )
            .Select(n => n.ToString())
            .ToList();

    /// <summary>Whether <paramref name="peer"/>, the connection's own address, is a named proxy.</summary>
    public bool Contains(IPAddress? peer)
    {
        if (peer is null)
            return false;
        var address = Plain(peer);
        return _addresses.Contains(address) || _networks.Any(network => network.Contains(address));
    }

    private static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
