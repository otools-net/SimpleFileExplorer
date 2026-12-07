using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Multipart uploads (<c>CreateMultipartUpload</c>, <c>UploadPart</c>, <c>UploadPartCopy</c>,
/// <c>CompleteMultipartUpload</c>, <c>AbortMultipartUpload</c>): a large file sent in parts, or an object over 5 GB
/// copied in ranges. The object appears only when completed; an abort drops the parts sent.
/// </summary>
internal sealed class S3Multipart(S3Objects objects)
{
    private S3Api Api => objects.Api;

    /// <summary>Starts an upload to <paramref name="key"/>; its id.</summary>
    public async Task<string> CreateAsync(string key, CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string> { ["uploads"] = "" };
        using var response = await Api.SendAsync(HttpMethod.Post, Api.AddressOf(key, query), cancellationToken);
        var answer = await S3Api.XmlOfAsync(response, cancellationToken);
        return answer.Elements().FirstOrDefault(e => e.Name.LocalName == "UploadId")?.Value is { Length: > 0 } id
            ? id
            : throw new RemoteStorageException(RemoteErrorKind.Unavailable, S3Errors.Unexpected);
    }

    /// <summary>Sends part <paramref name="number"/> (from 1); its ETag, for the completion.</summary>
    public async Task<string> UploadPartAsync(
        S3PartTarget target,
        int number,
        Stream content,
        long length,
        CancellationToken cancellationToken
    )
    {
        using var response = await Api.SendAsync(
            HttpMethod.Put,
            Api.AddressOf(target.Key, PartQuery(target, number)),
            S3Signer.UnsignedPayload,
            request => request.Content = S3Objects.Body(content, length),
            cancellationToken
        );
        if (!response.IsSuccessStatusCode)
            throw await S3Errors.FromAnswerAsync(response, cancellationToken);
        return response.Headers.ETag?.Tag
            ?? throw new RemoteStorageException(RemoteErrorKind.Unavailable, S3Errors.Unexpected);
    }

    /// <summary>
    /// Copies <paramref name="range"/> of <paramref name="source"/>'s bytes (both ends included) as part
    /// <paramref name="number"/>; its ETag.
    /// </summary>
    public async Task<string> CopyPartAsync(
        S3PartTarget target,
        int number,
        string source,
        (long From, long To) range,
        CancellationToken cancellationToken
    )
    {
        using var response = await Api.SendAsync(
            HttpMethod.Put,
            Api.AddressOf(target.Key, PartQuery(target, number)),
            cancellationToken,
            request =>
            {
                request.Headers.TryAddWithoutValidation("x-amz-copy-source", objects.CopySource(source));
                request.Headers.TryAddWithoutValidation(
                    "x-amz-copy-source-range",
                    FormattableString.Invariant($"bytes={range.From}-{range.To}")
                );
            }
        );
        var answer = await S3Api.XmlOfAsync(response, cancellationToken);
        return answer.Elements().FirstOrDefault(e => e.Name.LocalName == "ETag")?.Value is { Length: > 0 } tag
            ? tag
            : throw new RemoteStorageException(RemoteErrorKind.Unavailable, S3Errors.Unexpected);
    }

    /// <summary>Makes the object of the parts sent, in order.</summary>
    public async Task CompleteAsync(
        S3PartTarget target,
        IReadOnlyList<string> tags,
        CancellationToken cancellationToken
    )
    {
        var body = new XElement(
            "CompleteMultipartUpload",
            tags.Select(
                (tag, i) =>
                    new XElement(
                        "Part",
                        new XElement("PartNumber", (i + 1).ToString(CultureInfo.InvariantCulture)),
                        new XElement("ETag", tag)
                    )
            )
        );
        var bytes = Encoding.UTF8.GetBytes(body.ToString(SaveOptions.DisableFormatting));
        var query = new Dictionary<string, string> { ["uploadId"] = target.UploadId };
        using var response = await Api.SendAsync(
            HttpMethod.Post,
            Api.AddressOf(target.Key, query),
            S3Signer.PayloadHash(bytes),
            request =>
            {
                request.Content = new ByteArrayContent(bytes);
                request.Content.Headers.ContentType = new("application/xml");
            },
            cancellationToken
        );
        await S3Api.XmlOfAsync(response, cancellationToken);
    }

    /// <summary>
    /// Drops the parts of an upload given up; a failure to do so is left (a bucket's own rules clean up).
    /// </summary>
    public async Task AbortAsync(S3PartTarget target)
    {
        try
        {
            var query = new Dictionary<string, string> { ["uploadId"] = target.UploadId };
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var _ = await Api.SendAsync(HttpMethod.Delete, Api.AddressOf(target.Key, query), timeout.Token);
        }
        catch (Exception error) when (error is RemoteStorageException or OperationCanceledException) { }
    }

    private static Dictionary<string, string> PartQuery(S3PartTarget target, int number) =>
        new() { ["partNumber"] = number.ToString(CultureInfo.InvariantCulture), ["uploadId"] = target.UploadId };
}
