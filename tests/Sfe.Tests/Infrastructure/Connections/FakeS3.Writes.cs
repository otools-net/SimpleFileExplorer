using System.Collections.Specialized;
using System.Globalization;
using System.Net;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// FakeS3's writes: <c>PUT</c> (a body, or <c>x-amz-copy-source</c>), <c>DELETE</c>, <c>DeleteObjects</c> (asking for
/// <c>Content-MD5</c>, as AWS does), and multipart uploads (parts sent or copied by range, completed in order,
/// aborted).
/// </summary>
public sealed partial class FakeS3
{
    private readonly Dictionary<string, SortedDictionary<int, byte[]>> _uploads = [];

    /// <summary>Multipart uploads started and not completed nor aborted.</summary>
    public int OpenUploads => _uploads.Count;

    /// <summary>The largest source of one <c>CopyObject</c> (S3's: 5 GB); a larger one answers an error.</summary>
    public long MaxCopy { get; set; } = long.MaxValue;

    private HttpResponseMessage Put(HttpRequestMessage request, string key, NameValueCollection query, byte[] body)
    {
        var source = request.Headers.TryGetValues("x-amz-copy-source", out var values)
            ? SourceOf(values.Single())
            : null;
        if (query["uploadId"] is { } upload)
        {
            return PutPart(
                request,
                upload,
                int.Parse(query["partNumber"]!, CultureInfo.InvariantCulture),
                source,
                body
            );
        }
        if (source is null)
        {
            Put(key, body);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
        if (!_objects.TryGetValue(source, out var item))
            return Error(HttpStatusCode.NotFound, "NoSuchKey");
        if (item.Content.Length > MaxCopy)
            return Error(HttpStatusCode.BadRequest, "InvalidRequest");
        Put(key, item.Content);
        return Xml(HttpStatusCode.OK, new XElement(Xmlns + "CopyObjectResult", new XElement(Xmlns + "ETag", "\"e\"")));
    }

    private HttpResponseMessage PutPart(
        HttpRequestMessage request,
        string upload,
        int number,
        string? source,
        byte[] body
    )
    {
        if (!_uploads.TryGetValue(upload, out var parts))
            return Error(HttpStatusCode.NotFound, "NoSuchUpload");
        if (source is null)
        {
            parts[number] = body;
            var sent = new HttpResponseMessage(HttpStatusCode.OK);
            sent.Headers.ETag = new($"\"part{number}\"");
            return sent;
        }
        var range = request.Headers.GetValues("x-amz-copy-source-range").Single()["bytes=".Length..].Split('-');
        var (from, to) = (
            int.Parse(range[0], CultureInfo.InvariantCulture),
            int.Parse(range[1], CultureInfo.InvariantCulture)
        );
        parts[number] = _objects[source].Content[from..(to + 1)];
        return Xml(
            HttpStatusCode.OK,
            new XElement(Xmlns + "CopyPartResult", new XElement(Xmlns + "ETag", $"\"part{number}\""))
        );
    }

    private HttpResponseMessage Multipart(string key, NameValueCollection query, byte[] body)
    {
        if (query.AllKeys.Contains("uploads"))
        {
            var id = $"upload-{_uploads.Count + 1}-{Guid.NewGuid():N}";
            _uploads[id] = [];
            return Xml(
                HttpStatusCode.OK,
                new XElement(Xmlns + "InitiateMultipartUploadResult", new XElement(Xmlns + "UploadId", id))
            );
        }
        if (query["uploadId"] is not { } upload || !_uploads.Remove(upload, out var parts))
            return Error(HttpStatusCode.NotFound, "NoSuchUpload");
        var asked = XElement
            .Parse(System.Text.Encoding.UTF8.GetString(body))
            .Elements("Part")
            .Select(p => int.Parse(p.Element("PartNumber")!.Value, CultureInfo.InvariantCulture))
            .ToList();
        if (!asked.SequenceEqual(parts.Keys))
            return Error(HttpStatusCode.BadRequest, "InvalidPart");
        Put(key, [.. parts.Values.SelectMany(p => p)]);
        return Xml(HttpStatusCode.OK, new XElement(Xmlns + "CompleteMultipartUploadResult"));
    }

    private HttpResponseMessage Delete(string key, NameValueCollection query)
    {
        if (query["uploadId"] is { } upload)
            _uploads.Remove(upload);
        else
            _objects.Remove(key);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private HttpResponseMessage DeleteMany(HttpRequestMessage request, byte[] body)
    {
        if (request.Content?.Headers.ContentMD5 is null)
            return Error(HttpStatusCode.BadRequest, "InvalidRequest");
        foreach (var key in XElement.Parse(System.Text.Encoding.UTF8.GetString(body)).Elements("Object"))
            _objects.Remove(key.Element("Key")!.Value);
        return Xml(HttpStatusCode.OK, new XElement(Xmlns + "DeleteResult"));
    }

    /// <summary>The key of an <c>x-amz-copy-source</c> (<c>/bucket/key</c>, escaped).</summary>
    private static string? SourceOf(string header)
    {
        var parts = header.TrimStart('/').Split('/', 2);
        return parts.Length == 2 && Uri.UnescapeDataString(parts[0]) == Bucket
            ? string.Join('/', parts[1].Split('/').Select(Uri.UnescapeDataString))
            : null;
    }
}
