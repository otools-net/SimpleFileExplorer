using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// The requests on single objects: <c>HEAD</c>, <c>GET</c> (whole or a range), <c>PUT</c>, <c>CopyObject</c>,
/// <c>DELETE</c> and <c>DeleteObjects</c> (up to 1,000 keys at once). Keys are whole (the connection's root folder
/// included).
/// </summary>
internal sealed class S3Objects(S3Api api)
{
    /// <summary>The most keys one <c>DeleteObjects</c> takes.</summary>
    public const int DeleteBatch = 1000;

    public S3Api Api { get; } = api;

    /// <summary>The object of a key; null when there is none.</summary>
    public async Task<S3Object?> HeadAsync(string key, CancellationToken cancellationToken)
    {
        using var response = await Api.SendAsync(HttpMethod.Head, Api.AddressOf(key), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (!response.IsSuccessStatusCode)
            throw await S3Errors.FromAnswerAsync(response, cancellationToken);
        var headers = response.Content.Headers;
        return new S3Object(key, headers.ContentLength ?? 0, headers.LastModified?.UtcDateTime);
    }

    /// <summary>An object's content, or the part asked for (a service ignoring ranges answers it whole).</summary>
    public async Task<RemoteContent> GetAsync(string key, RemoteRange? range, CancellationToken cancellationToken)
    {
        var response = await Api.SendAsync(HttpMethod.Get, Api.AddressOf(key), cancellationToken, request =>
        {
            if (range is not null)
                request.Headers.Range = new RangeHeaderValue(range.From, range.To);
        });
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.PartialContent))
        {
            using (response)
                throw await S3Errors.FromAnswerAsync(response, cancellationToken);
        }
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var headers = response.Content.Headers;
        var type = headers.ContentType?.MediaType;
        if (response.StatusCode == HttpStatusCode.OK)
            return new RemoteContent(stream, headers.ContentLength, headers.ContentLength, ContentType: type);
        var served = headers.ContentRange is { From: { } from, To: { } to } ? new RemoteRange(from, to) : range;
        return new RemoteContent(stream, headers.ContentLength, headers.ContentRange?.Length, served, type);
    }

    /// <summary>Writes an object (over one of that key): <paramref name="content"/>, or nothing (a marker).</summary>
    public async Task PutAsync(string key, Stream? content, long length, CancellationToken cancellationToken)
    {
        using var response = await Api.SendAsync(
            HttpMethod.Put,
            Api.AddressOf(key),
            content is null ? S3Signer.EmptyPayload : S3Signer.UnsignedPayload,
            request => request.Content = Body(content, length),
            cancellationToken
        );
        if (!response.IsSuccessStatusCode)
            throw await S3Errors.FromAnswerAsync(response, cancellationToken);
    }

    /// <summary>Copies an object of at most 5 GB inside the bucket (<c>CopyObject</c>), over one of that key.</summary>
    public async Task CopyAsync(string from, string to, CancellationToken cancellationToken)
    {
        using var response = await Api.SendAsync(HttpMethod.Put, Api.AddressOf(to), cancellationToken, request =>
            request.Headers.TryAddWithoutValidation("x-amz-copy-source", CopySource(from))
        );
        await S3Api.XmlOfAsync(response, cancellationToken);
    }

    /// <summary>Deletes one object (a key without one is no failure: S3 says nothing of it).</summary>
    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        using var response = await Api.SendAsync(HttpMethod.Delete, Api.AddressOf(key), cancellationToken);
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
            throw await S3Errors.FromAnswerAsync(response, cancellationToken);
    }

    /// <summary>
    /// Deletes up to <see cref="DeleteBatch"/> objects in one request; <see cref="RemoteErrorKind.Refused"/> when the
    /// service kept some.
    /// </summary>
    public async Task DeleteManyAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        var body = new XElement(
            "Delete",
            new XElement("Quiet", "true"),
            keys.Select(k => new XElement("Object", new XElement("Key", k)))
        );
        var bytes = Encoding.UTF8.GetBytes(body.ToString(SaveOptions.DisableFormatting));
        var query = new Dictionary<string, string> { ["delete"] = "" };
        using var response = await Api.SendAsync(
            HttpMethod.Post,
            Api.AddressOf("", query),
            S3Signer.PayloadHash(bytes),
            request =>
            {
                request.Content = new ByteArrayContent(bytes);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
                // AWS asks for it on this request.
                request.Content.Headers.ContentMD5 = MD5.HashData(bytes);
            },
            cancellationToken
        );
        var answer = await S3Api.XmlOfAsync(response, cancellationToken);
        if (answer.Elements().Any(e => e.Name.LocalName == "Error"))
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The S3 storage didn't delete some of the items."
            );
        }
    }

    /// <summary>The <c>x-amz-copy-source</c> of a key: the bucket and the key, escaped as in an address.</summary>
    public string CopySource(string key) => $"/{Uri.EscapeDataString(Api.Credentials.Bucket)}/{S3Api.EscapeKey(key)}";

    /// <summary>A body of <paramref name="length"/> bytes, or an empty one.</summary>
    public static HttpContent Body(Stream? content, long length)
    {
        HttpContent body = content is null ? new ByteArrayContent([]) : new StreamContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        body.Headers.ContentLength = content is null ? 0 : length;
        return body;
    }
}
