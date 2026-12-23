using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Web;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// An S3 service in memory as SFE uses it (the transport given to
/// <see cref="Otools.Net.Sfe.Core.Connections.Outbound.OutboundPolicy"/>, so no test calls a real one): one bucket
/// addressed in the path (<see cref="Endpoint"/>/<see cref="Bucket"/>), objects by key, <c>ListObjectsV2</c> with
/// pages of <see cref="PageSize"/> and URL-encoded keys (spaces as <c>+</c>, as AWS writes them), <c>HEAD</c>,
/// <c>GET</c> with ranges; writes in FakeS3.Writes.cs. The access key and region of the <c>Authorization</c> header
/// are checked (the signature itself by <c>S3ProviderTests</c> and the live tests). Keeps every request;
/// <see cref="Failures"/> answers an error instead for a key, <see cref="Held"/> holds an answer back once done.
/// </summary>
public sealed partial class FakeS3 : HttpMessageHandler
{
    public const string Endpoint = "https://s3.example";
    public const string Region = "test-1";
    public const string Bucket = "media";
    public const string AccessKey = "AKIDTEST";
    public const string SecretKey = "secret/key+1";

    private readonly SortedDictionary<string, Item> _objects = new(StringComparer.Ordinal);

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>
    /// Errors to answer by key (<c>Photos/a.jpg</c>; empty for the bucket's own requests); a null answer lets the
    /// request through.
    /// </summary>
    public Dictionary<string, Func<HttpResponseMessage?>> Failures { get; } = [];

    /// <summary>
    /// Waits by key before answering, the request already carried out (<c>Copy/1</c>): a request cancelled while it
    /// waits was done all the same, as when SFE gives up on an answer still on its way.
    /// </summary>
    public Dictionary<string, Func<CancellationToken, Task>> Held { get; } = [];

    /// <summary>The most keys a listing answers at once.</summary>
    public int PageSize { get; set; } = 1000;

    /// <summary>The credentials SFE keeps for this bucket (as <c>S3Credentials</c> writes them).</summary>
    public static string Credentials(string region = Region, string accessKey = AccessKey) =>
        System.Text.Json.JsonSerializer.Serialize(
            new
            {
                endpoint = Endpoint,
                region,
                bucket = Bucket,
                accessKey,
                secretKey = SecretKey,
            }
        );

    public FakeS3 File(string key, string content = "", DateTime? modified = null) =>
        Put(key, Encoding.UTF8.GetBytes(content), modified);

    public FakeS3 Put(string key, byte[] content, DateTime? modified = null)
    {
        _objects[key] = new(content, modified ?? new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        return this;
    }

    /// <summary>A folder's marker: an empty object whose key ends in <c>/</c>.</summary>
    public FakeS3 Folder(string path) => Put(path + "/", []);

    public bool Has(string key) => _objects.ContainsKey(key);

    public IReadOnlyCollection<string> Keys => _objects.Keys;

    public string? Text(string key) =>
        _objects.TryGetValue(key, out var item) ? Encoding.UTF8.GetString(item.Content) : null;

    public byte[]? BytesOf(string key) => _objects.GetValueOrDefault(key)?.Content;

    public IEnumerable<HttpRequestMessage> Sent(HttpMethod method) => Requests.Where(r => r.Method == method);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        HttpResponseMessage answer;
        // A folder's objects are copied a few at once.
        lock (_objects)
        {
            Requests.Add(request);
            answer = Answer(request, body);
            answer.RequestMessage = request;
        }
        if (Held.TryGetValue(KeyOf(request.RequestUri!), out var hold))
            await hold(cancellationToken);
        return answer;
    }

    private static string KeyOf(Uri uri)
    {
        var parts = uri.AbsolutePath.Split('/', 3);
        return parts.Length == 3 ? string.Join('/', parts[2].Split('/').Select(Uri.UnescapeDataString)) : "";
    }

    private HttpResponseMessage Answer(HttpRequestMessage request, byte[] body)
    {
        if (SignInError(request) is { } refused)
            return refused;
        var uri = request.RequestUri!;
        var parts = uri.AbsolutePath.Split('/', 3);
        if (uri.Host != "s3.example" || parts.Length < 2 || Uri.UnescapeDataString(parts[1]) != Bucket)
            return Error(HttpStatusCode.NotFound, "NoSuchBucket");
        var key = KeyOf(uri);
        if (Failures.TryGetValue(key, out var failure) && failure() is { } failed)
            return failed;
        var query = HttpUtility.ParseQueryString(uri.Query);
        if (key.Length == 0)
            return BucketAnswer(request, query, body);
        return request.Method.Method switch
        {
            "HEAD" => Head(key),
            "GET" => Get(request, key),
            "PUT" => Put(request, key, query, body),
            "POST" => Multipart(key, query, body),
            "DELETE" => Delete(key, query),
            _ => new HttpResponseMessage(HttpStatusCode.MethodNotAllowed),
        };
    }

    private static HttpResponseMessage? SignInError(HttpRequestMessage request)
    {
        var authorization = request.Headers.TryGetValues("Authorization", out var values) ? values.Single() : "";
        if (!authorization.StartsWith("AWS4-HMAC-SHA256 Credential=", StringComparison.Ordinal))
            return Error(HttpStatusCode.Forbidden, "AccessDenied");
        if (!authorization.Contains($"Credential={AccessKey}/", StringComparison.Ordinal))
            return Error(HttpStatusCode.Forbidden, "InvalidAccessKeyId");
        if (authorization.Contains($"/{Region}/s3/aws4_request", StringComparison.Ordinal))
            return null;
        var wrong = Error(HttpStatusCode.BadRequest, "AuthorizationHeaderMalformed");
        wrong.Headers.Add("x-amz-bucket-region", Region);
        return wrong;
    }

    private HttpResponseMessage BucketAnswer(
        HttpRequestMessage request,
        System.Collections.Specialized.NameValueCollection query,
        byte[] body
    )
    {
        if (request.Method == HttpMethod.Post && query.AllKeys.Contains("delete"))
            return DeleteMany(request, body);
        if (request.Method != HttpMethod.Get || query["list-type"] != "2")
            return Error(HttpStatusCode.NotImplemented, "NotImplemented");
        return List(query);
    }

    private HttpResponseMessage List(System.Collections.Specialized.NameValueCollection query)
    {
        var prefix = query["prefix"] ?? "";
        var delimiter = query["delimiter"];
        var size = Math.Min(int.Parse(query["max-keys"] ?? "1000", CultureInfo.InvariantCulture), PageSize);
        var after = query["continuation-token"] is { } token
            ? Encoding.UTF8.GetString(Convert.FromBase64String(token))
            : null;
        var encode = query["encoding-type"] == "url";
        string Key(string key) => encode ? HttpUtility.UrlEncode(key) : key;

        // Each entry: an object's key, or a folder's prefix rolled up at the delimiter, in key order.
        var entries = _objects
            .Where(o => o.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(o =>
                RollUp(o.Key, prefix, delimiter) is { } folder
                    ? (Key: folder, Item: (Item?)null)
                    : (Key: o.Key, Item: (Item?)o.Value)
            )
            .DistinctBy(e => e.Key)
            .Where(e => after is null || string.CompareOrdinal(e.Key, after) > 0)
            .ToList();
        var page = entries.Take(size).ToList();
        var result = new XElement(
            Xmlns + "ListBucketResult",
            new XElement(Xmlns + "Name", Bucket),
            new XElement(Xmlns + "Prefix", Key(prefix)),
            encode ? new XElement(Xmlns + "EncodingType", "url") : null,
            new XElement(Xmlns + "IsTruncated", entries.Count > size ? "true" : "false"),
            entries.Count > size
                ? new XElement(
                    Xmlns + "NextContinuationToken",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(page[^1].Key))
                )
                : null,
            page.Where(e => e.Item is not null).Select(e => Contents(Key(e.Key), e.Item!)),
            page.Where(e => e.Item is null)
                .Select(e => new XElement(Xmlns + "CommonPrefixes", new XElement(Xmlns + "Prefix", Key(e.Key))))
        );
        return Xml(HttpStatusCode.OK, result);
    }

    private static string? RollUp(string key, string prefix, string? delimiter)
    {
        if (delimiter is null)
            return null;
        var at = key.IndexOf(delimiter, prefix.Length, StringComparison.Ordinal);
        return at < 0 ? null : key[..(at + delimiter.Length)];
    }

    private static XElement Contents(string key, Item item) =>
        new(
            Xmlns + "Contents",
            new XElement(Xmlns + "Key", key),
            new XElement(
                Xmlns + "LastModified",
                item.Modified.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)
            ),
            new XElement(Xmlns + "ETag", "\"etag\""),
            new XElement(Xmlns + "Size", item.Content.Length)
        );

    private HttpResponseMessage Head(string key)
    {
        if (!_objects.TryGetValue(key, out var item))
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent([]) };
        var content = new ByteArrayContent([]);
        content.Headers.ContentLength = item.Content.Length;
        content.Headers.LastModified = item.Modified;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private HttpResponseMessage Get(HttpRequestMessage request, string key)
    {
        if (_objects.GetValueOrDefault(key)?.Content is not { } bytes)
            return Error(HttpStatusCode.NotFound, "NoSuchKey");
        if (request.Headers.Range?.Ranges.SingleOrDefault() is not { From: { } from } range)
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        var to = Math.Min(range.To ?? bytes.Length - 1, bytes.Length - 1);
        var part = new ByteArrayContent(bytes[(int)from..(int)(to + 1)]);
        part.Headers.ContentRange = new ContentRangeHeaderValue(from, to, bytes.Length);
        return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = part };
    }

    private static readonly XNamespace Xmlns = "http://s3.amazonaws.com/doc/2006-03-01/";

    public static HttpResponseMessage Error(HttpStatusCode status, string code)
    {
        var error = new XElement("Error", new XElement("Code", code), new XElement("Message", "Told by the fake."));
        return Xml(status, error);
    }

    private static HttpResponseMessage Xml(HttpStatusCode status, XElement root) =>
        new(status) { Content = new StringContent(root.ToString(), Encoding.UTF8, "application/xml") };

    private sealed record Item(byte[] Content, DateTime Modified);
}
