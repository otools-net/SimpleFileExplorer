using System.Net.NetworkInformation;
using System.Net.Sockets;
using Otools.Net.Sfe.Api.Maintenance;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>This computer's network cards that mDNS may answer on.</summary>
public static class MdnsInterfaces
{
    /// <summary>
    /// The cards that are up, not loopback, support multicast and hold an IPv4 address of a private network
    /// (<see cref="LocalNetworkAddresses.IsPrivate"/>), one entry per such address.
    /// </summary>
    public static IReadOnlyList<MdnsInterface> OfThisComputer()
    {
        try
        {
            return [.. NetworkInterface.GetAllNetworkInterfaces().Where(IsUsable).SelectMany(Describe)];
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    private static bool IsUsable(NetworkInterface card) =>
        card.OperationalStatus == OperationalStatus.Up
        && card.NetworkInterfaceType != NetworkInterfaceType.Loopback
        && card.SupportsMulticast
        && card.Supports(NetworkInterfaceComponent.IPv4);

    private static IEnumerable<MdnsInterface> Describe(NetworkInterface card)
    {
        var properties = card.GetIPProperties();
        var index = properties.GetIPv4Properties()?.Index ?? -1;
        if (index < 0)
            return [];
        return properties
            .UnicastAddresses.Where(unicast =>
                unicast.Address.AddressFamily == AddressFamily.InterNetwork
                && LocalNetworkAddresses.IsPrivate(unicast.Address)
            )
            .Select(unicast => new MdnsInterface(index, unicast.Address, unicast.IPv4Mask));
    }
}
