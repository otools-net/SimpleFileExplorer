using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// A webhook receiver inside the test (the transport of an <c>OutboundPolicy</c>): keeps every request it gets and
/// answers the statuses queued (<see cref="Answer"/>), 204 when none is. <see cref="Verify"/> checks a signature as a
/// receiver following the Standard Webhooks specification would, written apart from SFE's own code.
/// </summary>
public sealed class WebhookReceiver : HttpMessageHandler
{
    private readonly ConcurrentQueue<HttpStatusCode> _answers = new();

    /// <summary>A request as it came.</summary>
    public sealed record Received(Uri Url, Dictionary<string, string> Headers, string Body);

    /// <summary>The requests received, in order.</summary>
    public ConcurrentQueue<Received> Requests { get; } = new();

    /// <summary>The next requests are answered with these statuses, in order.</summary>
    public void Answer(params HttpStatusCode[] statuses)
    {
        foreach (var status in statuses)
            _answers.Enqueue(status);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var headers = request
            .Headers.Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(h => h.Key.ToLowerInvariant(), h => string.Join(",", h.Value));
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new Received(request.RequestUri!, headers, body));
        var status = _answers.TryDequeue(out var queued) ? queued : HttpStatusCode.NoContent;
        var answer = new HttpResponseMessage(status);
        if ((int)status is >= 300 and < 400)
            answer.Headers.Location = new Uri("https://elsewhere.test/hook");
        return answer;
    }

    /// <summary>Whether the request is signed with <paramref name="secret"/> (<c>whsec_</c> and base64).</summary>
    public static bool Verify(Received request, string secret)
    {
        var id = request.Headers["webhook-id"];
        var timestamp = request.Headers["webhook-timestamp"];
        var key = Convert.FromBase64String(secret["whsec_".Length..]);
        var mac = new HMACSHA256(key).ComputeHash(Encoding.UTF8.GetBytes($"{id}.{timestamp}.{request.Body}"));
        var expected = "v1," + Convert.ToBase64String(mac);
        return request.Headers["webhook-signature"].Split(' ').Contains(expected);
    }

    /// <summary>The request's timestamp.</summary>
    public static DateTimeOffset TimeOf(Received request) =>
        DateTimeOffset.FromUnixTimeSeconds(
            long.Parse(request.Headers["webhook-timestamp"], CultureInfo.InvariantCulture)
        );
}
