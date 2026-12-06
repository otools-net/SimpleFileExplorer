using Microsoft.Net.Http.Headers;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A write's conditions on what is there (RFC 9110, §13): <c>If-Match</c> (an ETag of the file, or <c>*</c>: there
/// is one) and <c>If-None-Match</c> (<c>*</c>: nothing there, the way a client asks not to write over a file). Not
/// met: 412.
/// </summary>
internal static class DavConditions
{
    /// <summary>The request's conditions hold for <paramref name="existing"/> (null: nothing there).</summary>
    public static bool Hold(HttpRequest request, FileSystemInfo? existing)
    {
        var headers = request.GetTypedHeaders();
        var etag = existing is FileInfo file ? DavEntry.ETagOf(file) : null;
        var ifMatch = headers.IfMatch;
        if (ifMatch.Count > 0 && (existing is null || !ifMatch.Any(tag => Matches(tag, etag))))
            return false;
        var ifNoneMatch = headers.IfNoneMatch;
        return ifNoneMatch.Count == 0 || existing is null || !ifNoneMatch.Any(tag => Matches(tag, etag));
    }

    /// <summary>412: the file is not (or no longer) the one the client knows.</summary>
    public static Task FailedAsync(HttpContext context) =>
        DavAnswers.TextAsync(
            context,
            StatusCodes.Status412PreconditionFailed,
            "The file here is not the one your app expected: it was changed, made or removed meanwhile."
        );

    /// <summary>A weak comparison (RFC 9110, §8.8.3.2): the tags alike, W/ ignored; <c>*</c> matches any.</summary>
    private static bool Matches(EntityTagHeaderValue tag, string? etag) =>
        tag.Equals(EntityTagHeaderValue.Any) || (etag is not null && tag.Tag.Value == etag);
}
