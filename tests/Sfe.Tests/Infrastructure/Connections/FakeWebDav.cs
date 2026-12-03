using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security;
using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// A WebDAV server (RFC 4918) in memory as SFE uses it: the transport given to
/// <see cref="Otools.Net.Sfe.Core.Connections.Outbound.OutboundPolicy"/>, so no test calls a real server. Items by
/// decoded path below <see cref="Address"/>, HTTP Basic sign-in (<see cref="Name"/>, <see cref="Password"/>),
/// <c>PROPFIND</c> of depth 0 and 1 (items, quota), <c>GET</c> with ranges; writes in FakeWebDav.Writes.cs. Keeps every
/// request;
/// <see cref="Failures"/> answers an error instead for a path; <see cref="RedirectsFolders"/> answers a folder asked
/// without its <c>/</c> with a redirect (as Apache's mod_dav). <see cref="Nextcloud"/> makes one answering as a
/// Nextcloud does besides (FakeWebDav.Nextcloud.cs).
/// </summary>
public sealed partial class FakeWebDav : HttpMessageHandler
{
    public const string Address = "https://nas.example/remote/dav/";
    public const string Name = "ann";
    public const string Password = "pass word:1";

    /// <summary>The folder of the address, decoded (<see cref="Address"/>'s, or a Nextcloud account's files).</summary>
    private readonly string _top = "/remote/dav";

    private readonly SortedDictionary<string, Item> _items = new(StringComparer.Ordinal) { [""] = new(null) };

    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    /// <summary>Errors to answer by decoded path from the address (<c>Photos/a.jpg</c>).</summary>
    public Dictionary<string, Func<HttpResponseMessage>> Failures { get; } = [];

    public bool RedirectsFolders { get; set; }

    /// <summary>A <c>MKCOL</c> of a folder already there answers 201, changing nothing (as rclone's server).</summary>
    public bool MakesFoldersTwice { get; set; }

    /// <summary>Ranges are served; false: a <c>GET</c> always answers the whole file.</summary>
    public bool ServesRanges { get; set; } = true;

    /// <summary>The quota told (used and left); none when null.</summary>
    public (long Used, long Left)? Quota { get; set; }

    /// <summary>The credentials SFE keeps for this server (as <c>WebDavCredentials</c> writes them).</summary>
    public static string Credentials(string? address = null) =>
        $$"""{"address":"{{address ?? Address}}","name":"{{Name}}","password":"{{Password}}"}""";

    public void File(string path, string content = "", DateTime? modified = null) =>
        _items[path] = new(Encoding.UTF8.GetBytes(content), modified ?? new DateTime(2026, 1, 2, 3, 4, 5));

    public void Folder(string path) => _items[path] = new(null);

    public bool Has(string path) => _items.ContainsKey(path);

    public string? Text(string path) =>
        _items.TryGetValue(path, out var item) && item.Content is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    public DateTime? ModifiedOf(string path) => _items.GetValueOrDefault(path)?.Modified;

    public IEnumerable<(HttpRequestMessage Request, string Body)> Sent(string method) =>
        Requests.Where(r => r.Request.Method.Method == method);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var bytes = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        Requests.Add((request, Encoding.UTF8.GetString(bytes)));
        var answer = Answer(request, bytes);
        answer.RequestMessage = request;
        return answer;
    }

    private HttpResponseMessage Answer(HttpRequestMessage request, byte[] body)
    {
        if (request.Headers.Authorization is not { Scheme: "Basic" } auth || auth.Parameter != Basic())
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        if (IsNextcloud && NextcloudAnswer(request) is { } answered)
            return answered;
        if (PathOf(request.RequestUri!) is not { } path)
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        if (Failures.TryGetValue(path, out var failure))
            return failure();
        var asFolder = request.RequestUri!.AbsolutePath.EndsWith('/');
        if (RedirectsFolders && !asFolder && _items.GetValueOrDefault(path) is { IsFolder: true } && path.Length > 0)
        {
            var moved = new HttpResponseMessage(HttpStatusCode.MovedPermanently);
            // As Apache writes it: escapes in lower case.
            var location = System.Text.RegularExpressions.Regex.Replace(
                request.RequestUri.AbsoluteUri + "/",
                "%[0-9A-F]{2}",
                m => m.Value.ToLowerInvariant()
            );
            moved.Headers.Location = new Uri(location);
            return moved;
        }
        return request.Method.Method switch
        {
            "PROPFIND" => PropFind(request, path),
            "GET" => Get(request, path),
            "PUT" => Put(request, path, body),
            "MKCOL" => MakeFolder(path),
            "MOVE" or "COPY" => Relocate(request, path),
            "DELETE" => Delete(path),
            _ => new HttpResponseMessage(HttpStatusCode.MethodNotAllowed),
        };
    }

    private HttpResponseMessage PropFind(HttpRequestMessage request, string path)
    {
        if (!_items.TryGetValue(path, out var item))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        var depth = request.Headers.TryGetValues("Depth", out var values) ? values.Single() : "infinity";
        var quota = Requests[^1].Body.Contains("quota-used-bytes", StringComparison.Ordinal);
        var xml = new StringBuilder("""<?xml version="1.0" encoding="utf-8"?><d:multistatus xmlns:d="DAV:">""");
        xml.Append(Response(path, item, quota));
        if (depth == "1" && item.IsFolder)
        {
            foreach (var (child, entry) in _items.Where(i => i.Key.Length > 0 && Parent(i.Key) == path))
                xml.Append(Response(child, entry, false));
        }
        xml.Append("</d:multistatus>");
        return new HttpResponseMessage(HttpStatusCode.MultiStatus)
        {
            Content = new StringContent(xml.ToString(), Encoding.UTF8, "application/xml"),
        };
    }

    private string Response(string path, Item item, bool quota)
    {
        var props = new StringBuilder(NextcloudProps(path, item));
        if (quota)
        {
            if (Quota is { } told)
            {
                props.Append(
                    CultureInfo.InvariantCulture,
                    $"<d:quota-used-bytes>{told.Used}</d:quota-used-bytes>"
                        + $"<d:quota-available-bytes>{told.Left}</d:quota-available-bytes>"
                );
            }
        }
        else
        {
            props.Append(item.IsFolder ? "<d:resourcetype><d:collection/></d:resourcetype>" : "<d:resourcetype/>");
            if (item.Content is { } bytes)
                props.Append(CultureInfo.InvariantCulture, $"<d:getcontentlength>{bytes.Length}</d:getcontentlength>");
            props.Append($"<d:getlastmodified>{item.Modified:R}</d:getlastmodified>");
        }
        var href = SecurityElement.Escape(HrefOf(path, item.IsFolder));
        return $"<d:response><d:href>{href}</d:href><d:propstat><d:prop>{props}</d:prop>"
            + "<d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>";
    }

    private HttpResponseMessage Get(HttpRequestMessage request, string path)
    {
        if (_items.GetValueOrDefault(path) is not { Content: { } bytes })
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        if (!ServesRanges || request.Headers.Range?.Ranges.SingleOrDefault() is not { From: { } from } range)
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        var to = Math.Min(range.To ?? bytes.Length - 1, bytes.Length - 1);
        var part = new ByteArrayContent(bytes[(int)from..(int)(to + 1)]);
        part.Headers.ContentRange = new ContentRangeHeaderValue(from, to, bytes.Length);
        return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = part };
    }

    /// <summary>The decoded path from the address of a request's; null outside it.</summary>
    private string? PathOf(Uri address)
    {
        var full = Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/');
        if (address.Host != "nas.example" || !full.StartsWith(_top, StringComparison.Ordinal))
            return null;
        return full[_top.Length..].Trim('/');
    }

    /// <summary>As servers write them: an absolute path, each name escaped, folders ending in <c>/</c>.</summary>
    private string HrefOf(string path, bool folder)
    {
        var top = string.Join('/', _top.Split('/').Select(Uri.EscapeDataString));
        return path.Length == 0
            ? top + "/"
            : top + "/" + string.Join('/', path.Split('/').Select(Uri.EscapeDataString)) + (folder ? "/" : "");
    }

    private static string Parent(string path) => path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : "";

    private static string Basic() => Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Name}:{Password}"));

    private sealed record Item(byte[]? Content, DateTime Modified = default)
    {
        public bool IsFolder => Content is null;
    }
}
