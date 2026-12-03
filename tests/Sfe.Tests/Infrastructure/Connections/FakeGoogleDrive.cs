using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Web;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// Google's token endpoint and Drive's REST API v3 as SFE uses them, in memory (shapes from Google's reference,
/// agents/docs/features/google-drive.md): the transport given to
/// <see cref="Otools.Net.Sfe.Core.Connections.Outbound.OutboundPolicy"/>, so no test calls Google. Items by id under My
/// Drive (<see cref="RootId"/>, also <c>root</c>) or a shared drive; queries of the shapes SFE sends; content with
/// ranges; writes and resumable uploads (FakeGoogleDrive.Writes.cs), changes and thumbnails
/// (FakeGoogleDrive.Changes.cs). Keeps every request; <see cref="Failures"/> answers an error instead for a path.
/// </summary>
public sealed partial class FakeGoogleDrive : HttpMessageHandler
{
    public const string RootId = "0AMyDriveRootPk9PVA";
    public const string ClientId = "123-abc.apps.googleusercontent.com";
    public const string ClientSecret = "client-secret";
    public const string RefreshToken = "refresh-1";
    public const string GoodCode = "the-code";

    private readonly Dictionary<string, Item> _items = [];
    private readonly Dictionary<string, string> _drives = [];
    private int _tokens;
    private int _nextId = 100;

    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    /// <summary>The access token Drive takes now; a new one each refresh.</summary>
    public string AccessToken { get; private set; } = "";

    /// <summary>Items per page, whatever the request asks (tests make pages small).</summary>
    public int? PageSize { get; set; }

    /// <summary>Errors to answer by path (<c>/drive/v3/about</c>): status, JSON body (or text), headers.</summary>
    public Dictionary<string, Func<HttpResponseMessage>> Failures { get; } = [];

    /// <summary>The storage quota; no limit when null.</summary>
    public long? Limit { get; set; } = 15_000_000_000;

    /// <summary>Refresh tokens Google still takes.</summary>
    public HashSet<string> RefreshTokens { get; } = [RefreshToken];

    /// <summary>Calls to the token endpoint that refreshed an access token.</summary>
    public int Refreshes { get; private set; }

    /// <summary>A file of <paramref name="content"/> in the folder of id <paramref name="parent"/>.</summary>
    public string File(
        string parent,
        string name,
        string content = "",
        string mimeType = "application/octet-stream",
        bool canEdit = true,
        string? id = null
    ) => Add(new Item(id ?? NewId(), name, mimeType, parent, Encoding.UTF8.GetBytes(content), canEdit));

    public string Folder(string parent, string name, bool canEdit = true, string? id = null) =>
        Add(new Item(id ?? NewId(), name, "application/vnd.google-apps.folder", parent, null, canEdit));

    public string SharedDrive(string name, string? id = null)
    {
        id ??= NewId();
        _drives[id] = name;
        return id;
    }

    public int Queries(string? name = null) =>
        Requests.Count(r =>
            r.Request.RequestUri!.AbsolutePath == "/drive/v3/files"
            && (name is null || Query(r.Request)["q"]!.Contains($"name = '{name}'", StringComparison.Ordinal))
        );

    public (HttpRequestMessage Request, string Body) Last(string path) =>
        Requests.Last(r => r.Request.RequestUri!.AbsolutePath == path);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var bytes = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var body = Encoding.UTF8.GetString(bytes);
        Requests.Add((request, body));
        var path = request.RequestUri!.AbsolutePath;
        var answer =
            Failures.TryGetValue(path, out var failure) ? failure()
            : request.RequestUri.Host == "oauth2.googleapis.com" ? Token(HttpUtility.ParseQueryString(body))
            : request.Headers.Authorization?.Parameter != AccessToken || AccessToken.Length == 0
                ? Error(HttpStatusCode.Unauthorized, "authError")
            : Drive(request, path, bytes);
        answer.RequestMessage = request;
        return answer;
    }

    public static HttpResponseMessage Error(HttpStatusCode status, string reason) =>
        Json(
            status,
            new JsonObject
            {
                ["error"] = new JsonObject
                {
                    ["code"] = (int)status,
                    ["message"] = reason,
                    ["errors"] = new JsonArray(new JsonObject { ["reason"] = reason }),
                },
            }
        );

    private HttpResponseMessage Token(System.Collections.Specialized.NameValueCollection form)
    {
        if (form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
            return Json(HttpStatusCode.Unauthorized, new JsonObject { ["error"] = "invalid_client" });
        var grant = form["grant_type"];
        var known = grant switch
        {
            "authorization_code" => form["code"] == GoodCode && form["code_verifier"] is { Length: > 0 },
            "refresh_token" => RefreshTokens.Contains(form["refresh_token"] ?? ""),
            _ => false,
        };
        if (!known)
            return Json(HttpStatusCode.BadRequest, new JsonObject { ["error"] = "invalid_grant" });

        AccessToken = $"ya29.access-{++_tokens}";
        if (grant == "refresh_token")
            Refreshes++;
        var answer = new JsonObject
        {
            ["access_token"] = AccessToken,
            ["expires_in"] = 3599,
            ["token_type"] = "Bearer",
            ["scope"] = "https://www.googleapis.com/auth/drive",
        };
        if (grant == "authorization_code")
            answer["refresh_token"] = RefreshToken;
        return Json(HttpStatusCode.OK, answer);
    }

    private HttpResponseMessage Drive(HttpRequestMessage request, string path, byte[] body)
    {
        var query = Query(request);
        if (Write(request, path, body) is { } written)
            return written;
        if (Changes(request, path) is { } changes)
            return changes;
        if (path == "/drive/v3/about")
            return About();
        if (path == "/drive/v3/drives")
        {
            return Json(
                HttpStatusCode.OK,
                new JsonObject { ["drives"] = new JsonArray([.. _drives.Select(DriveJson)]) }
            );
        }

        if (path == "/drive/v3/files")
            return List(query);
        if (FileId().Match(path) is { Success: true } match)
        {
            var id = match.Groups["id"].Value == "root" ? RootId : match.Groups["id"].Value;
            if (!_items.TryGetValue(id, out var item) && id != RootId)
                return Error(HttpStatusCode.NotFound, "notFound");
            if (query["alt"] == "media")
                return Content(request, item);
            return Json(HttpStatusCode.OK, item is null ? RootJson() : ItemJson(item));
        }
        return Error(HttpStatusCode.NotFound, "notFound");
    }

    private static JsonObject RootJson() =>
        new()
        {
            ["id"] = RootId,
            ["name"] = "My Drive",
            ["mimeType"] = "application/vnd.google-apps.folder",
        };

    private HttpResponseMessage About() =>
        Json(
            HttpStatusCode.OK,
            new JsonObject
            {
                ["user"] = new JsonObject
                {
                    ["emailAddress"] = "alice@example.org",
                    ["permissionId"] = "perm-alice",
                    ["displayName"] = "Alice",
                },
                ["storageQuota"] = Limit is { } limit
                    ? new JsonObject { ["limit"] = $"{limit}", ["usage"] = "1234" }
                    : new JsonObject { ["usage"] = "1234" },
            }
        );

    /// <summary>A query <c>'parent' in parents and trashed = false [and name = 'x']</c>, in pages by name.</summary>
    private HttpResponseMessage List(System.Collections.Specialized.NameValueCollection query)
    {
        var shape = ListQuery().Match(query["q"] ?? "");
        if (!shape.Success)
            return Error(HttpStatusCode.BadRequest, "invalidQuery");
        var parent = shape.Groups["parent"].Value == "root" ? RootId : shape.Groups["parent"].Value;
        var name = shape.Groups["name"].Success ? Unquoted(shape.Groups["name"].Value) : null;
        var all = _items
            .Values.Where(i =>
                i.Parent == parent
                && !IsTrashed(i)
                && (name is null || i.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            )
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var size = PageSize ?? int.Parse(query["pageSize"] ?? "100");
        var start = int.Parse(query["pageToken"] ?? "0");
        var page = all.Skip(start).Take(size);
        var answer = new JsonObject { ["files"] = new JsonArray([.. page.Select(ItemJson)]) };
        if (start + size < all.Count)
            answer["nextPageToken"] = $"{start + size}";
        return Json(HttpStatusCode.OK, answer);
    }

    private static HttpResponseMessage Content(HttpRequestMessage request, Item? item)
    {
        if (item?.Content is not { } bytes)
            return Error(HttpStatusCode.Forbidden, "fileNotDownloadable");
        if (request.Headers.Range?.Ranges.SingleOrDefault() is not { } range)
            return Bytes(HttpStatusCode.OK, bytes);
        var from = range.From ?? 0;
        if (from >= bytes.Length)
            return Error(HttpStatusCode.RequestedRangeNotSatisfiable, "requestedRangeNotSatisfiable");
        var to = Math.Min(range.To ?? bytes.Length - 1, bytes.Length - 1);
        var answer = Bytes(HttpStatusCode.PartialContent, bytes[(int)from..(int)(to + 1)]);
        answer.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, bytes.Length);
        return answer;
    }

    private JsonObject ItemJson(Item item)
    {
        var json = new JsonObject
        {
            ["id"] = item.Id,
            ["name"] = item.Name,
            ["mimeType"] = item.MimeType,
            ["modifiedTime"] = item.Modified ?? "2026-03-04T05:06:07.000Z",
            ["createdTime"] = "2026-01-02T03:04:05.000Z",
            ["parents"] = new JsonArray(item.Parent),
            ["trashed"] = IsTrashed(item),
            ["capabilities"] = new JsonObject { ["canEdit"] = item.CanEdit, ["canAddChildren"] = item.CanEdit },
        };
        if (
            item.Content is { } bytes
            && !item.MimeType.StartsWith("application/vnd.google-apps.", StringComparison.Ordinal)
        )
        {
            json["size"] = $"{bytes.Length}";
            json["md5Checksum"] = Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(bytes));
        }
        Thumbnail(json, item);
        if (DriveOf(item.Parent) is { } drive)
            json["driveId"] = drive;
        return json;
    }

    private string? DriveOf(string parent)
    {
        for (var at = parent; ; at = _items[at].Parent)
        {
            if (_drives.ContainsKey(at))
                return at;
            if (!_items.ContainsKey(at))
                return null;
        }
    }

    private static JsonObject DriveJson(KeyValuePair<string, string> drive) =>
        new()
        {
            ["id"] = drive.Key,
            ["name"] = drive.Value,
            ["capabilities"] = new JsonObject { ["canAddChildren"] = true },
        };

    private string Add(Item item)
    {
        // "root" names My Drive in queries and bodies, as at Google.
        if (item.Parent == "root")
            item = item with { Parent = RootId };
        _items[item.Id] = item;
        _log.Add((item.Id, false));
        return item.Id;
    }

    private string NewId() => $"1fakeId{_nextId++}xYz";

    private static System.Collections.Specialized.NameValueCollection Query(HttpRequestMessage request) =>
        HttpUtility.ParseQueryString(request.RequestUri!.Query);

    private static string Unquoted(string text) => text.Replace("\\'", "'").Replace("\\\\", "\\");

    private static HttpResponseMessage Json(HttpStatusCode status, JsonNode body) =>
        new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Bytes(HttpStatusCode status, byte[] bytes) =>
        new(status) { Content = new ByteArrayContent(bytes) };

    [GeneratedRegex(@"^/drive/v3/files/(?<id>[^/]+)$")]
    private static partial Regex FileId();

    [GeneratedRegex(@"^'(?<parent>[^']+)' in parents and trashed = false(?: and name = '(?<name>(?:[^'\\]|\\.)*)')?$")]
    private static partial Regex ListQuery();

    private sealed record Item(
        string Id,
        string Name,
        string MimeType,
        string Parent,
        byte[]? Content,
        bool CanEdit,
        bool Trashed = false,
        string? Modified = null
    );
}
