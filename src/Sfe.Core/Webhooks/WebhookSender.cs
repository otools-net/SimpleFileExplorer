using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// One attempt at a message: a signed POST through <see cref="OutboundPolicy"/> (the rule of
/// <see cref="WebhookAddresses"/>: hosts allowed, the address checked when connecting, redirects never followed),
/// within <see cref="WebhookTimings.Timeout"/>; the answer's body is never read, only its status.
/// </summary>
public sealed class WebhookSender(OutboundPolicy outbound, WebhookTimings timings, TimeProvider clock)
{
    /// <summary>The <c>User-Agent</c> of the calls.</summary>
    public const string UserAgent = "SFE-Webhooks";

    // One client per rule (the configuration may change): each keeps its connections.
    private readonly ConcurrentDictionary<string, HttpClient> _clients = new();

    /// <summary>Sends the message once and says how it went.</summary>
    public async Task<WebhookAttempt> SendAsync(
        WebhookMessage message,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        var watch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(timings.Timeout);
        try
        {
            using var request = RequestOf(message);
            using var answer = await ClientOf(options)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return VerdictOf((int)answer.StatusCode, Elapsed(watch));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            var seconds = (int)timings.Timeout.TotalSeconds;
            return Retry(
                Elapsed(watch),
                $"The receiver didn't answer within {seconds} seconds. SFE will try again later."
            );
        }
        catch (Exception error) when (error is HttpRequestException or RemoteStorageException)
        {
            return FailureOf(error, Elapsed(watch));
        }
    }

    private HttpRequestMessage RequestOf(WebhookMessage message)
    {
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds();
        var request = new HttpRequestMessage(HttpMethod.Post, message.Url)
        {
            Content = new StringContent(message.Body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.Add(WebhookSignature.IdHeader, message.MessageId);
        request.Headers.Add(
            WebhookSignature.TimestampHeader,
            timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture)
        );
        request.Headers.Add(
            WebhookSignature.SignatureHeader,
            WebhookSignature.Sign(message.Secret, message.MessageId, timestamp, message.Body)
        );
        return request;
    }

    private HttpClient ClientOf(ConnectionOptions options)
    {
        var rule = WebhookAddresses.RuleOf(options);
        var key = $"{rule.PrivateAddresses}|{string.Join(',', rule.TypedHosts ?? [])}";
        return _clients.GetOrAdd(key, _ => outbound.CreateClient(rule));
    }

    private static WebhookAttempt VerdictOf(int status, int duration) =>
        status switch
        {
            >= 200 and < 300 => new(WebhookVerdict.Delivered, status, duration, null),
            >= 300 and < 400 => new(
                WebhookVerdict.GiveUp,
                status,
                duration,
                "The receiver answered with a redirect. SFE doesn't follow redirects, so use the address that the redirect "
                    + "leads to."
            ),
            (int)HttpStatusCode.Gone => new(
                WebhookVerdict.Gone,
                status,
                duration,
                "The receiver says this address is gone for good (410), so SFE turned the webhook off."
            ),
            408 or 429 or >= 500 => new(
                WebhookVerdict.Retry,
                status,
                duration,
                $"The receiver answered with the status {status}. SFE will try again later."
            ),
            _ => new(
                WebhookVerdict.GiveUp,
                status,
                duration,
                $"The receiver refused the message ({status}). SFE doesn't send it again."
            ),
        };

    private static WebhookAttempt FailureOf(Exception error, int duration)
    {
        var refused = error as RemoteStorageException ?? error.InnerException as RemoteStorageException;
        if (refused?.Kind == RemoteErrorKind.Refused)
        {
            return new(
                WebhookVerdict.GiveUp,
                null,
                duration,
                "The server's rules don't let the server call this address. The address is on the server's own "
                    + "computer or on its network, or its host isn't allowed."
            );
        }
        return Retry(duration, "SFE couldn't reach the receiver. It will try again later.");
    }

    private static WebhookAttempt Retry(int duration, string error) => new(WebhookVerdict.Retry, null, duration, error);

    private static int Elapsed(Stopwatch watch) => (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds);
}
