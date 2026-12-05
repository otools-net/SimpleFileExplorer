using System.Net;
using System.Net.Sockets;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// One UDP socket on port 5353 of every address, shared with the system's own mDNS service (address reuse), member of
/// the group 224.0.0.251 on each card answered on. Received packets say which card they came in on; a send picks its
/// card first, so the two are kept in turn.
/// </summary>
public sealed class UdpMdnsTransport : IMdnsTransport
{
    /// <summary>The IP time to live of mDNS packets (RFC 6762 §11): receivers may check it, to refuse routed ones.
    /// </summary>
    private const int MulticastHops = 255;

    private readonly Socket _socket;
    private readonly SemaphoreSlim _sending = new(1, 1);
    private readonly byte[] _buffer = new byte[9000];

    /// <summary>Opens the socket and joins the group on <paramref name="interfaces"/>.</summary>
    /// <exception cref="SocketException">The port can't be shared, or no card could join the group.</exception>
    public UdpMdnsTransport(IReadOnlyList<MdnsInterface> interfaces)
    {
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            Open(interfaces);
        }
        catch
        {
            _socket.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<MdnsPacket> ReceiveAsync(CancellationToken cancellationToken)
    {
        var anyone = new IPEndPoint(IPAddress.Any, 0);
        var received = await _socket.ReceiveMessageFromAsync(_buffer, SocketFlags.None, anyone, cancellationToken);
        return new MdnsPacket(
            _buffer.AsSpan(0, received.ReceivedBytes).ToArray(),
            (IPEndPoint)received.RemoteEndPoint,
            received.PacketInformation.Interface
        );
    }

    /// <inheritdoc />
    public async Task SendAsync(MdnsReply reply, MdnsInterface via, CancellationToken cancellationToken)
    {
        await _sending.WaitAsync(cancellationToken);
        try
        {
            var card = via.Address.GetAddressBytes();
            _socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, card);
            await _socket.SendToAsync(reply.Packet, SocketFlags.None, reply.Destination, cancellationToken);
        }
        finally
        {
            _sending.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _socket.Dispose();
        _sending.Dispose();
    }

    private void Open(IReadOnlyList<MdnsInterface> interfaces)
    {
        _socket.ExclusiveAddressUse = false;
        _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
        _socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, MulticastHops);
        // On: this computer's own resolver (ping sfe.local on the server) hears the answers too.
        _socket.MulticastLoopback = true;
        _socket.Bind(new IPEndPoint(IPAddress.Any, MdnsResponder.Port));
        var joined = 0;
        foreach (var card in interfaces)
        {
            if (TryJoin(card))
                joined++;
        }

        if (joined == 0)
            throw new SocketException((int)SocketError.AddressNotAvailable);
    }

    private bool TryJoin(MdnsInterface card)
    {
        try
        {
            var membership = new MulticastOption(MdnsResponder.Group, card.Address);
            _socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, membership);
            return true;
        }
        catch (SocketException)
        {
            // A card without multicast (a VPN, some virtual cards): the others still answer.
            return false;
        }
    }
}
