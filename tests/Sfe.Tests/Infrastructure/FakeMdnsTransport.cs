using System.Collections.Concurrent;
using System.Threading.Channels;
using Otools.Net.Sfe.Api.LocalName;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>An mDNS transport without a network: the test hands packets in and reads what was sent.</summary>
internal sealed class FakeMdnsTransport : IMdnsTransport
{
    private readonly Channel<MdnsPacket> _incoming = Channel.CreateUnbounded<MdnsPacket>();
    private readonly SemaphoreSlim _sends = new(0);

    /// <summary>What was sent, in order.</summary>
    public ConcurrentQueue<MdnsReply> Sent { get; } = new();

    /// <summary>Hands <paramref name="packet"/> to the responder.</summary>
    public void Receive(MdnsPacket packet) => _incoming.Writer.TryWrite(packet);

    /// <summary>Waits until <paramref name="count"/> messages were sent in all.</summary>
    public async Task WaitForSentAsync(int count, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (Sent.Count < count)
            await _sends.WaitAsync(timeout.Token);
    }

    public async Task<MdnsPacket> ReceiveAsync(CancellationToken cancellationToken) =>
        await _incoming.Reader.ReadAsync(cancellationToken);

    public Task SendAsync(MdnsReply reply, MdnsInterface via, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Sent.Enqueue(reply);
        _sends.Release();
        return Task.CompletedTask;
    }

    public void Dispose() => _sends.Dispose();
}
