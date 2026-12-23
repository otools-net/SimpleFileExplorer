using System.Net;
using System.Net.Sockets;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// One run of the responder over a transport: probes the name (RFC 6762 §8.1), announces it twice (§8.3), answers
/// queries until SFE stops, then says goodbye (§10.1). When another device answers for the name, before or after, it
/// logs a warning and keeps quiet: no new name is picked, the administrator chooses one.
/// </summary>
public sealed class MdnsSession(
    MdnsResponder responder,
    IMdnsTransport transport,
    LocalNameStatus status,
    ILogger logger,
    MdnsTiming timing
)
{
    /// <summary>Errors in a row after which the socket is given up.</summary>
    private const int MaxReceiveErrors = 10;

    private const int Probes = 3;

    private MdnsHost Host => responder.Host;

    /// <summary>Runs until <paramref name="stopping"/> or a name conflict.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var listening = ListenAsync(quiet);
        try
        {
            await ProbeAsync(quiet.Token);
            status.Set(LocalNameState.Announced, Host);
            await AnnounceAsync(quiet.Token);
            await listening;
        }
        catch (OperationCanceledException) when (quiet.IsCancellationRequested)
        {
            // SFE stops, or another device took the name.
        }
        finally
        {
            await quiet.CancelAsync();
        }

        await IgnoreCancellation(listening);
        if (stopping.IsCancellationRequested && status.State == LocalNameState.Announced)
            await SayGoodbyeAsync();
    }

    /// <summary>Handles one received packet: a claim on the name, or a query to answer once announced.</summary>
    private async Task HandleAsync(MdnsPacket packet, CancellationTokenSource quiet)
    {
        var via = Host.Interfaces.FirstOrDefault(card => card.Index == packet.InterfaceIndex);
        if (via is null || DnsReader.Read(packet.Data) is not { } message)
            return;
        if (!IsOurs(packet.Source.Address) && responder.IsClaimedBy(message))
        {
            status.Set(LocalNameState.Conflict, Host);
            logger.LogWarning(
                "{Sender} answers for {Name} on the local network: SFE stops announcing it. Choose another name on the "
                    + "installation page (Administration › System › Installation), then restart SFE.",
                packet.Source.Address,
                Host.HostName
            );
            await quiet.CancelAsync();
            return;
        }

        if (status.State == LocalNameState.Announced && responder.Answer(message, packet.Source, via) is { } reply)
            await SendAsync(reply, via, quiet.Token);
    }

    private async Task ListenAsync(CancellationTokenSource quiet)
    {
        var errors = 0;
        while (!quiet.IsCancellationRequested)
        {
            MdnsPacket packet;
            try
            {
                packet = await transport.ReceiveAsync(quiet.Token);
                errors = 0;
            }
            catch (SocketException ex) when (++errors < MaxReceiveErrors)
            {
                logger.LogDebug(ex, "mDNS: a packet could not be received");
                continue;
            }

            await HandleAsync(packet, quiet);
        }
    }

    private async Task ProbeAsync(CancellationToken cancellationToken)
    {
        for (var i = 0; i < Probes; i++)
        {
            foreach (var via in Host.Interfaces)
            {
                await SendAsync(
                    new MdnsReply(responder.Probe(via), MdnsResponder.GroupEndPoint),
                    via,
                    cancellationToken
                );
            }

            await Task.Delay(timing.ProbeInterval, cancellationToken);
        }
    }

    private async Task AnnounceAsync(CancellationToken cancellationToken)
    {
        for (var i = 0; i < 2; i++)
        {
            if (i > 0)
                await Task.Delay(timing.AnnounceInterval, cancellationToken);
            foreach (var via in Host.Interfaces)
            {
                var announcement = new MdnsReply(responder.Announcement(via), MdnsResponder.GroupEndPoint);
                await SendAsync(announcement, via, cancellationToken);
            }
        }
    }

    /// <summary>Tells caches to forget the records at once, so that a stopped SFE isn't looked for (§10.1).</summary>
    private async Task SayGoodbyeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        foreach (var via in Host.Interfaces)
        {
            var goodbye = new MdnsReply(responder.Announcement(via, goodbye: true), MdnsResponder.GroupEndPoint);
            await SendAsync(goodbye, via, timeout.Token);
        }
    }

    private async Task SendAsync(MdnsReply reply, MdnsInterface via, CancellationToken cancellationToken)
    {
        try
        {
            await transport.SendAsync(reply, via, cancellationToken);
        }
        catch (SocketException ex)
        {
            // A card gone down, a network unreachable for a moment: the next query is answered again.
            logger.LogDebug(ex, "mDNS: could not send to {Destination} on {Card}", reply.Destination, via.Address);
        }
    }

    private bool IsOurs(IPAddress address)
    {
        var ipv4 = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return Host.Interfaces.Any(card => card.Address.Equals(ipv4));
    }

    private static async Task IgnoreCancellation(Task task)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            // Stopped with the session.
        }
    }
}
