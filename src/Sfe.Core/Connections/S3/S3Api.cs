using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// The requests SFE sends to an S3 service: an object's address from its key (each part escaped, <c>/</c> kept), the
/// query in canonical order, signed (<see cref="S3Signer"/>) at the time of <paramref name="clock"/>. No redirect is
/// followed (<see cref="Outbound.OutboundPolicy"/> follows none): a bucket in another region answers an error.
/// </summary>
internal sealed class S3Api(HttpClient http, S3Credentials credentials, TimeProvider clock)
{
    /// <summary>The most of an XML answer read (a page of 1,000 keys is well under it).</summary>
    private const int MaxAnswerBytes = 16 * 1024 * 1024;

    public S3Credentials Credentials { get; } = credentials;

    /// <summary>The address of <paramref name="key"/> (empty: the bucket) with <paramref name="query"/>.</summary>
    public Uri AddressOf(string key, IEnumerable<KeyValuePair<string, string>>? query = null)
    {
        var path = EscapeKey(key);
        var pairs = (query ?? [])
            .Select(p => (Name: Uri.EscapeDataString(p.Key), Value: Uri.EscapeDataString(p.Value)))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ThenBy(p => p.Value, StringComparer.Ordinal)
            .Select(p => $"{p.Name}={p.Value}");
        var text = string.Join('&', pairs);
        return new Uri(Credentials.BucketAddress, text.Length == 0 ? path : $"{path}?{text}");
    }

    /// <summary>
    /// A key as it goes in an address or in <c>x-amz-copy-source</c>: each part between <c>/</c> escaped (RFC 3986).
    /// </summary>
    public static string EscapeKey(string key) => string.Join('/', key.Split('/').Select(Uri.EscapeDataString));

    /// <summary>
    /// Sends a request made by <paramref name="fill"/> (its headers and content), signed for
    /// <paramref name="payloadHash"/>; the answer whatever its status (the caller reads it), its headers read only.
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        Uri address,
        string payloadHash,
        Action<HttpRequestMessage> fill,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(method, address);
        fill(request);
        S3Signer.Sign(request, Credentials, payloadHash, clock.GetUtcNow());
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && S3Errors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }

    /// <summary>A request with no body to send.</summary>
    public Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        Uri address,
        CancellationToken cancellationToken,
        Action<HttpRequestMessage>? fill = null
    ) => SendAsync(method, address, S3Signer.EmptyPayload, fill ?? (_ => { }), cancellationToken);

    /// <summary>
    /// The XML of an answer (bounded: an answer larger than any S3 sends is a failure), or the error it tells.
    /// </summary>
    public static async Task<XElement> XmlOfAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
            throw await S3Errors.FromAnswerAsync(response, cancellationToken);
        var root = await ReadXmlAsync(response, MaxAnswerBytes, cancellationToken)
            ?? throw new RemoteStorageException(RemoteErrorKind.Unavailable, S3Errors.Unexpected);
        // A copy or a multipart upload may fail after its 200 was sent: the error is then the answer's body.
        if (root.Name.LocalName == "Error")
            throw S3Errors.FromError(response, root);
        return root;
    }

    /// <summary>The XML read from an answer of at most <paramref name="limit"/> bytes; null when it has none.</summary>
    public static async Task<XElement?> ReadXmlAsync(
        HttpResponseMessage response,
        int limit,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var held = new MemoryStream();
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (held.Length + read > limit)
                    throw new RemoteStorageException(RemoteErrorKind.Unavailable, S3Errors.Unexpected);
                held.Write(buffer, 0, read);
            }
            if (held.Length == 0)
                return null;
            held.Position = 0;
            var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit };
            using var reader = System.Xml.XmlReader.Create(held, settings);
            return XElement.Load(reader);
        }
        catch (Exception error) when (S3Errors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }
}
