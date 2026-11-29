using System.Net;
using System.Xml;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// A WebDAV server's answers and failures as one <see cref="RemoteStorageException"/> (RFC 4918's status codes,
/// agents/docs/features/webdav.md). The messages name no address, name or password.
/// </summary>
internal static class WebDavErrors
{
    /// <summary>A failure to reach the server or to read its answer; null when it is not one.</summary>
    public static RemoteStorageException? Map(Exception error) =>
        error switch
        {
            RemoteStorageException => null,
            // The address check of OutboundPolicy, made while connecting.
            HttpRequestException { InnerException: RemoteStorageException refused } => refused,
            HttpRequestException or TaskCanceledException or IOException => new(
                RemoteErrorKind.Unavailable,
                "The WebDAV server cannot be reached from this server now.",
                inner: error
            ),
            // An answer of another shape: a proxy's page, a cut answer.
            XmlException or FormatException => new(
                RemoteErrorKind.Unavailable,
                "The WebDAV server answered something unexpected.",
                inner: error
            ),
            _ => null,
        };

    /// <summary>The error of an answer that is not a success.</summary>
    public static RemoteStorageException FromAnswer(HttpResponseMessage response)
    {
        var status = response.StatusCode;
        var (kind, said) = (int)status switch
        {
            401 => (RemoteErrorKind.CredentialsEnded, "refused the name or password"),
            403 => (RemoteErrorKind.Refused, "refused to do it"),
            404 or 410 => (RemoteErrorKind.NotFound, "has nothing there"),
            // A new item's folder is missing (MKCOL, PUT, MOVE and COPY's destination).
            409 => (RemoteErrorKind.NotFound, "has no folder there"),
            412 => (RemoteErrorKind.Exists, "already has an item of that name"),
            413 or 507 => (RemoteErrorKind.TooLarge, "has no room for it"),
            423 => (RemoteErrorKind.Refused, "has the item locked"),
            429 => (RemoteErrorKind.RateLimited, "asks to wait"),
            >= 300 and < 400 => (RemoteErrorKind.Unavailable, "sent the request elsewhere"),
            >= 500 => (RemoteErrorKind.Unavailable, "failed"),
            _ => (RemoteErrorKind.Refused, "refused the request"),
        };
        TimeSpan? retryAfter =
            kind == RemoteErrorKind.RateLimited || status == HttpStatusCode.ServiceUnavailable
                ? RetryAfter(response)
                : null;
        return new RemoteStorageException(kind, $"The WebDAV server {said} ({(int)status}).", retryAfter);
    }

    private static TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - DateTimeOffset.UtcNow is { Ticks: > 0 } wait ? wait : TimeSpan.Zero,
            _ => null,
        };
}
