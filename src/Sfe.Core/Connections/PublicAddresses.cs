using System.Net;
using System.Net.Sockets;

namespace Otools.Net.Sfe.Core.Connections;

/// <summary>
/// Which addresses are on the internet, for <see cref="OutboundPolicy.IsPublic"/>: not this computer, not its
/// network, not a range kept for special uses, and not an IPv6 address carrying an IPv4 one that is any of those
/// (NAT64, 6to4, Teredo, IPv4-compatible): such an address reaches the IPv4 one through a gateway.
/// </summary>
internal static class PublicAddresses
{
    /// <summary>Whether the server may call <paramref name="address"/> for a person who typed a host name.</summary>
    public static bool Contains(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? IsPublicV6(address)
            : IsPublicV4(address.GetAddressBytes());
    }

    private static bool IsPublicV6(IPAddress address)
    {
        // Unique local fc00::/7, link-local fe80::/10, site-local, multicast.
        if (
            address.IsIPv6LinkLocal
            || address.IsIPv6SiteLocal
            || address.IsIPv6UniqueLocal
            || address.IsIPv6Multicast
        )
            return false;

        var bytes = address.GetAddressBytes();
        if (IsSpecialV6(bytes))
            return false;
        return CarriedV4(bytes).All(carried => IsPublicV4(carried));
    }

    /// <summary>Documentation 2001:db8::/32, NAT64 for local use 64:ff9b:1::/48, discard-only 100::/64.</summary>
    private static bool IsSpecialV6(byte[] bytes) =>
        bytes is [0x20, 0x01, 0x0d, 0xb8, ..]
        || bytes is [0x00, 0x64, 0xff, 0x9b, 0x00, 0x01, ..]
        || (bytes is [0x01, 0x00, ..] && bytes[2..8].All(b => b == 0));

    /// <summary>The IPv4 addresses an IPv6 address carries, if it is of a kind that carries any.</summary>
    private static IEnumerable<byte[]> CarriedV4(byte[] bytes)
    {
        if (bytes is [0x00, 0x64, 0xff, 0x9b, ..] && bytes[4..12].All(b => b == 0))
        {
            yield return bytes[12..]; // NAT64 64:ff9b::/96
        }
        else if (bytes is [0x20, 0x02, ..])
        {
            yield return bytes[2..6]; // 6to4 2002::/16
        }
        else if (bytes is [0x20, 0x01, 0x00, 0x00, ..])
        {
            // Teredo 2001::/32: its server, then the client's address, written inverted.
            yield return bytes[4..8];
            yield return bytes[12..].Select(b => (byte)~b).ToArray();
        }
        else if (bytes[..12].All(b => b == 0))
        {
            yield return bytes[12..]; // IPv4-compatible ::a.b.c.d (deprecated, still routed by some stacks)
        }
    }

    private static bool IsPublicV4(byte[] bytes) =>
        bytes switch
        {
            [0 or 10 or 127, ..] => false,
            [100, >= 64 and <= 127, ..] => false, // carrier-grade NAT 100.64.0.0/10
            [169, 254, ..] => false, // link-local, cloud metadata
            [172, >= 16 and <= 31, ..] => false,
            [192, 168, ..] => false,
            [192, 0, 0 or 2, ..] => false, // IETF protocol assignments 192.0.0.0/24, documentation 192.0.2.0/24
            [198, 18 or 19, ..] => false, // benchmarking 198.18.0.0/15
            [198, 51, 100, ..] or [203, 0, 113, ..] => false, // documentation
            [>= 224, ..] => false, // multicast, reserved, broadcast
            _ => true,
        };
}
