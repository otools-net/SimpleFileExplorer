namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// The network the announcer works on: this computer's cards and a UDP socket on the mDNS port. The tests' servers
/// replace it, so that no test sends multicast.
/// </summary>
public class MdnsNetwork
{
    /// <summary>The cards that may be answered on (<see cref="MdnsInterfaces.OfThisComputer"/>).</summary>
    public virtual IReadOnlyList<MdnsInterface> Cards() => MdnsInterfaces.OfThisComputer();

    /// <summary>Opens the transport on <paramref name="cards"/>.</summary>
    /// <exception cref="System.Net.Sockets.SocketException">The mDNS port can't be used.</exception>
    public virtual IMdnsTransport Open(IReadOnlyList<MdnsInterface> cards) => new UdpMdnsTransport(cards);
}
