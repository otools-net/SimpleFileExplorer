using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// The changes and thumbnails of <see cref="FakeGoogleDrive"/>: every item added or changed is written in a log
/// whose length is the page token (<c>changes/startPageToken</c>), <c>changes</c> answers the items changed since a
/// token as they are now (once each, a file deleted for good as <c>removed</c>), of My Drive or of one shared drive
/// (<c>driveId</c>), a token below <see cref="ForgottenBefore"/> refused. Changes "made at Google" by
/// <see cref="Rename"/>, <see cref="MoveTo"/>, <see cref="Trash"/>, <see cref="Delete"/>. Pictures and videos have a
/// thumbnail link at <c>lh3.googleusercontent.com</c>, answered with a text naming the file and the size asked.
/// </summary>
public sealed partial class FakeGoogleDrive
{
    public const string ThumbnailHost = "lh3.googleusercontent.com";

    private readonly List<(string Id, bool Removed)> _log = [];
    private readonly Dictionary<string, JsonObject> _media = [];

    /// <summary>Page tokens below it are refused (as one Drive no longer knows).</summary>
    public int ForgottenBefore { get; set; }

    /// <summary>The page token of now.</summary>
    public int ChangeToken => _log.Count;

    public void Rename(string id, string name) => Change(id, _items[id] with { Name = name });

    public void MoveTo(string id, string parent) =>
        Change(id, _items[id] with { Parent = parent == "root" ? RootId : parent });

    public void Trash(string id) => Change(id, _items[id] with { Trashed = true });

    public void Restore(string id) => Change(id, _items[id] with { Trashed = false });

    /// <summary>Deleted for good: told as <c>removed</c>.</summary>
    public void Delete(string id)
    {
        _items.Remove(id);
        _log.Add((id, true));
    }

    /// <summary>The size (and length) Drive tells of a picture or video.</summary>
    public void Media(string id, int width, int height, long? durationMillis = null, int rotation = 0) =>
        _media[id] = durationMillis is { } length
            ? new JsonObject
            {
                ["videoMediaMetadata"] = new JsonObject
                {
                    ["width"] = width,
                    ["height"] = height,
                    ["durationMillis"] = $"{length}",
                },
            }
            : new JsonObject
            {
                ["imageMediaMetadata"] = new JsonObject
                {
                    ["width"] = width,
                    ["height"] = height,
                    ["rotation"] = rotation,
                },
            };

    private void Change(string id, Item item)
    {
        _items[id] = item;
        _log.Add((id, false));
    }

    private HttpResponseMessage? Changes(HttpRequestMessage request, string path)
    {
        if (request.RequestUri!.Host == ThumbnailHost)
            return ThumbnailOf(path);
        if (path == "/drive/v3/changes/startPageToken")
            return Json(HttpStatusCode.OK, new JsonObject { ["startPageToken"] = $"{ChangeToken}" });
        if (path != "/drive/v3/changes")
            return null;

        var query = Query(request);
        if (!int.TryParse(query["pageToken"], out var from) || from < ForgottenBefore || from > _log.Count)
            return Error(HttpStatusCode.NotFound, "notFound");
        var drive = query["driveId"];
        var size = PageSize ?? int.Parse(query["pageSize"] ?? "100");
        var end = Math.Min(_log.Count, from + size);
        var changes = _log[from..end]
            .Select((entry, i) => (entry.Id, At: from + i))
            .Where(c => _log.FindLastIndex(end - 1, end - from, e => e.Id == c.Id) == c.At)
            .Where(c => InCorpus(c.Id, drive))
            .Select(c => ChangeJson(c.Id));
        var answer = new JsonObject { ["changes"] = new JsonArray([.. changes]) };
        answer[end < _log.Count ? "nextPageToken" : "newStartPageToken"] = $"{end}";
        return Json(HttpStatusCode.OK, answer);
    }

    /// <summary>A file deleted for good is told to every corpus (the fake no longer knows where it was).</summary>
    private bool InCorpus(string id, string? drive) =>
        !_items.TryGetValue(id, out var item) || DriveOf(item.Parent) == drive;

    private JsonObject ChangeJson(string id)
    {
        var json = new JsonObject
        {
            ["changeType"] = "file",
            ["fileId"] = id,
            ["removed"] = !_items.ContainsKey(id),
        };
        if (_items.TryGetValue(id, out var item))
            json["file"] = ItemJson(item);
        return json;
    }

    /// <summary>What Drive tells of a file's thumbnail, added to its JSON.</summary>
    private void Thumbnail(JsonObject json, Item item)
    {
        var picture =
            item.MimeType.StartsWith("image/", StringComparison.Ordinal)
            || item.MimeType.StartsWith("video/", StringComparison.Ordinal);
        json["hasThumbnail"] = picture;
        if (picture)
            json["thumbnailLink"] = $"https://{ThumbnailHost}/drive-storage/thumb-{item.Id}=s220";
        if (_media.TryGetValue(item.Id, out var media))
        {
            foreach (var (name, value) in media)
                json[name] = value!.DeepClone();
        }
    }

    private HttpResponseMessage ThumbnailOf(string path)
    {
        var match = ThumbnailPath().Match(path);
        if (!match.Success || !_items.ContainsKey(match.Groups["id"].Value))
            return Error(HttpStatusCode.NotFound, "notFound");
        var answer = Bytes(
            HttpStatusCode.OK,
            Encoding.UTF8.GetBytes($"thumbnail {match.Groups["id"].Value} {match.Groups["size"].Value}")
        );
        answer.Content.Headers.ContentType = new("image/png");
        return answer;
    }

    [GeneratedRegex(@"^/drive-storage/thumb-(?<id>[^=]+)=s(?<size>\d+)$")]
    private static partial Regex ThumbnailPath();
}
