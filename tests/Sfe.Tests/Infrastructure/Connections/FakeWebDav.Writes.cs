using System.Globalization;
using System.Net;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// The writes of <see cref="FakeWebDav"/>: <c>PUT</c> (<c>If-None-Match: *</c>, <c>X-OC-MTime</c>), <c>MKCOL</c>,
/// <c>MOVE</c> and <c>COPY</c> (<c>Destination</c>, <c>Overwrite</c>), <c>DELETE</c>; the statuses of RFC 4918 (409
/// when the folder above is missing, 405 for a folder already there, 412 for an item not overwritten).
/// </summary>
public sealed partial class FakeWebDav
{
    private HttpResponseMessage Put(HttpRequestMessage request, string path, byte[] body)
    {
        if (!_items.TryGetValue(Parent(path), out var parent) || !parent.IsFolder)
            return new HttpResponseMessage(HttpStatusCode.Conflict);
        var existing = _items.GetValueOrDefault(path);
        if (existing is { IsFolder: true })
            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        if (existing is not null && request.Headers.IfNoneMatch.Any(tag => tag.Tag == "*"))
            return new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
        var modified = request.Headers.TryGetValues("X-OC-MTime", out var values)
            ? DateTimeOffset.FromUnixTimeSeconds(long.Parse(values.Single(), CultureInfo.InvariantCulture)).UtcDateTime
            : DateTime.UtcNow;
        _items[path] = new(body, modified);
        return new HttpResponseMessage(existing is null ? HttpStatusCode.Created : HttpStatusCode.NoContent);
    }

    private HttpResponseMessage MakeFolder(string path)
    {
        if (_items.TryGetValue(path, out var there))
        {
            return MakesFoldersTwice && there.IsFolder
                ? new HttpResponseMessage(HttpStatusCode.Created)
                : new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        }
        if (!_items.TryGetValue(Parent(path), out var parent) || !parent.IsFolder)
            return new HttpResponseMessage(HttpStatusCode.Conflict);
        _items[path] = new(null, DateTime.UtcNow);
        return new HttpResponseMessage(HttpStatusCode.Created);
    }

    private HttpResponseMessage Relocate(HttpRequestMessage request, string path)
    {
        if (!_items.ContainsKey(path))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        var destination = request.Headers.GetValues("Destination").Single();
        if (PathOf(new Uri(destination)) is not { Length: > 0 } to || to == path)
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        if (!_items.TryGetValue(Parent(to), out var parent) || !parent.IsFolder)
            return new HttpResponseMessage(HttpStatusCode.Conflict);
        var overwrite = !request.Headers.TryGetValues("Overwrite", out var values) || values.Single() == "T";
        var existed = _items.ContainsKey(to);
        if (existed && !overwrite)
            return new HttpResponseMessage(HttpStatusCode.PreconditionFailed);

        Remove(to);
        var tree = TreeOf(path).ToList();
        if (request.Method.Method == "MOVE")
            Remove(path);
        foreach (var (at, item) in tree)
            _items[to + at[path.Length..]] = item;
        return new HttpResponseMessage(existed ? HttpStatusCode.NoContent : HttpStatusCode.Created);
    }

    private HttpResponseMessage Delete(string path)
    {
        if (path.Length == 0 || !_items.ContainsKey(path))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        Remove(path);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private IEnumerable<KeyValuePair<string, Item>> TreeOf(string path) =>
        _items.Where(i => i.Key == path || i.Key.StartsWith(path + "/", StringComparison.Ordinal));

    private void Remove(string path)
    {
        foreach (var key in TreeOf(path).Select(i => i.Key).ToList())
            _items.Remove(key);
    }
}
