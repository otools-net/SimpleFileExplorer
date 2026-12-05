namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Carries mDNS packets: <see cref="UdpMdnsTransport"/> on the network, a fake one in the tests (no multicast there).
/// </summary>
public interface IMdnsTransport : IDisposable
{
    /// <summary>The next packet received on the mDNS port, of the group or sent to this computer alone.</summary>
    Task<MdnsPacket> ReceiveAsync(CancellationToken cancellationToken);

    /// <summary>Sends <paramref name="reply"/> out of the card <paramref name="via"/>.</summary>
    Task SendAsync(MdnsReply reply, MdnsInterface via, CancellationToken cancellationToken);
}
