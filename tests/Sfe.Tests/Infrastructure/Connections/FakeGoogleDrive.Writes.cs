using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// The writes of <see cref="FakeGoogleDrive"/>: <c>files</c> created (POST), changed (PATCH: name, date, trashed,
/// <c>addParents</c> with the one parent removed), copied (files only), and resumable uploads (<c>/upload/drive/v3
/// </c>: a session at a <c>Location</c>, parts by <c>Content-Range</c> answered 308 with the <c>Range</c> held, the
/// file made with the last byte). Several items may share a name, as at Google.
/// </summary>
public sealed partial class FakeGoogleDrive
{
    private const int PartMultiple = 256 * 1024;

    private readonly Dictionary<string, Session> _sessions = [];

    /// <summary>The items of a folder (not in the trash), by name, as (id, name).</summary>
    public IReadOnlyList<(string Id, string Name)> ChildrenOf(string parent) =>
        [
            .. _items
                .Values.Where(i => i.Parent == (parent == "root" ? RootId : parent) && !IsTrashed(i))
                .OrderBy(i => i.Name, StringComparer.Ordinal)
                .Select(i => (i.Id, i.Name)),
        ];

    /// <summary>The id of the one item of that name in a folder (not in the trash).</summary>
    public string IdOf(string parent, string name) => ChildrenOf(parent).Single(c => c.Name == name).Id;

    public string TextOf(string id) => Encoding.UTF8.GetString(_items[id].Content!);

    public bool IsTrashed(string id) => IsTrashed(_items[id]);

    public string? ModifiedOf(string id) => _items[id].Modified;

    /// <summary>Upload sessions started and not finished.</summary>
    public int OpenSessions => _sessions.Values.Count(s => s.FileId is null);

    private HttpResponseMessage? Write(HttpRequestMessage request, string path, byte[] body)
    {
        var method = request.Method;
        if (path == "/upload/drive/v3/files")
            return method == HttpMethod.Post ? StartUpload(request, body) : UploadPart(request, body);
        if (method == HttpMethod.Post && path == "/drive/v3/files")
            return Create(Metadata(body));
        if (method == HttpMethod.Post && FileCopy().Match(path) is { Success: true } copy)
            return Copy(copy.Groups["id"].Value, Metadata(body));
        if (method == HttpMethod.Patch && FileId().Match(path) is { Success: true } change)
            return Update(request, change.Groups["id"].Value, Metadata(body));
        return null;
    }

    private HttpResponseMessage Create(JsonObject metadata)
    {
        if (ParentIn(metadata) is not { } parent)
            return Error(HttpStatusCode.NotFound, "notFound");
        var mimeType = (string?)metadata["mimeType"] ?? "application/octet-stream";
        var content = mimeType == "application/vnd.google-apps.folder" ? null : Array.Empty<byte>();
        var item = new Item(NewId(), (string?)metadata["name"] ?? "Untitled", mimeType, parent, content, true);
        Add(item);
        return Json(HttpStatusCode.OK, ItemJson(item));
    }

    private HttpResponseMessage Copy(string id, JsonObject metadata)
    {
        if (!_items.TryGetValue(id, out var item) || IsTrashed(item))
            return Error(HttpStatusCode.NotFound, "notFound");
        if (item.Content is null)
            return Error(HttpStatusCode.Forbidden, "cannotCopyFile");
        var parent = metadata["parents"] is null ? item.Parent : ParentIn(metadata);
        if (parent is null)
            return Error(HttpStatusCode.NotFound, "notFound");
        var name = (string?)metadata["name"] ?? $"Copy of {item.Name}";
        var copy = item with
        {
            Id = NewId(),
            Name = name,
            Parent = parent,
            Content = [.. item.Content],
            CanEdit = true,
        };
        Add(copy);
        return Json(HttpStatusCode.OK, ItemJson(copy));
    }

    /// <summary>A change; an item has one parent: adding one without removing it is refused, as at Google.</summary>
    private HttpResponseMessage Update(HttpRequestMessage request, string id, JsonObject metadata)
    {
        if (!_items.TryGetValue(id, out var item))
            return Error(HttpStatusCode.NotFound, "notFound");
        var query = Query(request);
        if (query["addParents"] is { } add)
        {
            if (query["removeParents"] != item.Parent)
                return Error(HttpStatusCode.Forbidden, "cannotAddParent");
            if (!IsFolderId(add))
                return Error(HttpStatusCode.NotFound, "notFound");
            item = item with { Parent = add == "root" ? RootId : add };
        }
        item = item with
        {
            Name = (string?)metadata["name"] ?? item.Name,
            Trashed = (bool?)metadata["trashed"] ?? item.Trashed,
            Modified = (string?)metadata["modifiedTime"] ?? item.Modified,
        };
        Change(id, item);
        return Json(HttpStatusCode.OK, ItemJson(item));
    }

    private HttpResponseMessage StartUpload(HttpRequestMessage request, byte[] body)
    {
        var metadata = Metadata(body);
        if (Query(request)["uploadType"] != "resumable" || ParentIn(metadata) is not { } parent)
            return Error(HttpStatusCode.BadRequest, "badRequest");
        if (!request.Headers.TryGetValues("X-Upload-Content-Length", out var lengths))
            return Error(HttpStatusCode.BadRequest, "badRequest");
        var id = $"session-{_sessions.Count + 1}";
        _sessions[id] = new Session((string)metadata["name"]!, parent, long.Parse(lengths.Single()), new());
        var answer = new HttpResponseMessage(HttpStatusCode.OK);
        answer.Headers.Location = new Uri(
            $"https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable&upload_id={id}"
        );
        return answer;
    }

    /// <summary>A part (<c>bytes a-b/n</c>), or a question of how far it is (<c>bytes */n</c>).</summary>
    private HttpResponseMessage UploadPart(HttpRequestMessage request, byte[] body)
    {
        var id = Query(request)["upload_id"] ?? "";
        if (request.Method != HttpMethod.Put || !_sessions.TryGetValue(id, out var session))
            return Error(HttpStatusCode.NotFound, "notFound");
        if (session.FileId is { } done)
            return Json(HttpStatusCode.OK, ItemJson(_items[done]));
        var headers = request.Content?.Headers;
        var range = headers?.TryGetValues("Content-Range", out var values) == true ? values.Single() : "";
        var part = ContentRange().Match(range);
        if (!part.Success || long.Parse(part.Groups["total"].Value) != session.Length)
            return Error(HttpStatusCode.BadRequest, "badContentRange");

        // A part elsewhere than where the session is is not kept: the answer tells where it is.
        if (part.Groups["from"].Success && long.Parse(part.Groups["from"].Value) == session.Data.Length)
        {
            var last = session.Data.Length + body.Length == session.Length;
            if (!last && body.Length % PartMultiple != 0)
                return Error(HttpStatusCode.BadRequest, "badChunkSize");
            session.Data.Write(body);
        }
        return session.Data.Length == session.Length ? Made(session) : Incomplete(session);
    }

    private HttpResponseMessage Made(Session session)
    {
        var bytes = session.Data.ToArray();
        var item = new Item(NewId(), session.Name, "application/octet-stream", session.Parent, bytes, true);
        Add(item);
        session.FileId = item.Id;
        return Json(HttpStatusCode.OK, ItemJson(item));
    }

    private static HttpResponseMessage Incomplete(Session session)
    {
        var answer = new HttpResponseMessage((HttpStatusCode)308);
        if (session.Data.Length > 0)
            answer.Headers.TryAddWithoutValidation("Range", $"bytes=0-{session.Data.Length - 1}");
        return answer;
    }

    private string? ParentIn(JsonObject metadata)
    {
        var parent = metadata["parents"]?.AsArray().SingleOrDefault()?.GetValue<string>() ?? RootId;
        return IsFolderId(parent) ? (parent == "root" ? RootId : parent) : null;
    }

    private bool IsFolderId(string id) =>
        id is "root" or RootId
        || _drives.ContainsKey(id)
        || _items.TryGetValue(id, out var item) && item.Content is null && !IsTrashed(item);

    /// <summary>In the trash, or in a folder that is.</summary>
    private bool IsTrashed(Item item)
    {
        for (var at = item; ; at = _items[at.Parent])
        {
            if (at.Trashed)
                return true;
            if (!_items.ContainsKey(at.Parent))
                return false;
        }
    }

    private static JsonObject Metadata(byte[] body) => body.Length == 0 ? [] : JsonNode.Parse(body)?.AsObject() ?? [];

    [GeneratedRegex(@"^/drive/v3/files/(?<id>[^/]+)/copy$")]
    private static partial Regex FileCopy();

    [GeneratedRegex(@"^bytes (?:(?<from>\d+)-(?<to>\d+)|\*)/(?<total>\d+)$")]
    private static partial Regex ContentRange();

    private sealed class Session(string name, string parent, long length, MemoryStream data)
    {
        public string Name { get; } = name;
        public string Parent { get; } = parent;
        public long Length { get; } = length;
        public MemoryStream Data { get; } = data;
        public string? FileId { get; set; }
    }
}
