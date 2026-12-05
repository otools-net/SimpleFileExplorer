using System.Net;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>A network card the responder answers on: its IPv4 address on a private network and that network's mask.
/// </summary>
/// <param name="Index">The card's IPv4 interface index (what a received packet says it came in on).</param>
/// <param name="Address">Its address, of a private network (RFC 1918).</param>
/// <param name="Mask">Its network's mask.</param>
public sealed record MdnsInterface(int Index, IPAddress Address, IPAddress Mask)
{
    /// <summary>
    /// <paramref name="other"/> is on this card's network: only such senders are answered (RFC 6762 §11), so a
    /// packet routed from elsewhere learns nothing.
    /// </summary>
    public bool IsOnSameNetwork(IPAddress other)
    {
        if (other.IsIPv4MappedToIPv6)
            other = other.MapToIPv4();
        if (other.AddressFamily != Address.AddressFamily)
            return false;
        var (ours, theirs, mask) = (Address.GetAddressBytes(), other.GetAddressBytes(), Mask.GetAddressBytes());
        for (var i = 0; i < ours.Length; i++)
        {
            if ((ours[i] & mask[i]) != (theirs[i] & mask[i]))
                return false;
        }

        return true;
    }
}
