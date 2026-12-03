namespace Otools.Net.Sfe.Core.Connections.Outbound;

/// <summary>
/// Refuses a request the <see cref="OutboundRule"/> does not allow before it leaves, and gives up on a provider
/// that does not start answering in time (<see cref="OutboundPolicy.AnswerTimeout"/>).
/// </summary>
internal sealed class OutboundGuard(OutboundRule rule, HttpMessageHandler transport) : DelegatingHandler(transport)
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (request.RequestUri is not { } address || !rule.Allows(address))
        {
            // The host only: a path or a query may hold a token.
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                $"The server does not call '{request.RequestUri?.Host}' for this kind of connection."
            );
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(OutboundPolicy.AnswerTimeout);
        // A body counts the limit from its last bytes sent: a large file sent whole is not cut.
        if (request.Content is { } body and not OutboundBody)
            request.Content = new OutboundBody(body, () => Extend(timeout));
        try
        {
            return await base.SendAsync(request, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Unavailable,
                "The storage service did not answer in time."
            );
        }
    }

    /// <summary>Counts the limit again from now; nothing once the request has ended.</summary>
    private static void Extend(CancellationTokenSource timeout)
    {
        try
        {
            timeout.CancelAfter(OutboundPolicy.AnswerTimeout);
        }
        catch (ObjectDisposedException) { }
    }
}
