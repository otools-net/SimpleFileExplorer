using System.Net;
using System.Xml;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// An S3 service's answers and failures as one <see cref="RemoteStorageException"/>: by the error's code when the
/// answer has one (<c>NoSuchKey</c>, <c>SignatureDoesNotMatch</c>…), else by its status. The messages name the status
/// and the code only: never a key, the bucket, the access key or what the service says of the signature.
/// </summary>
internal static class S3Errors
{
    public const string Unexpected = "The S3 storage answered something unexpected.";

    /// <summary>The most of an error's answer read.</summary>
    private const int MaxErrorBytes = 64 * 1024;

    /// <summary>A failure to reach the service or to read its answer; null when it is not one.</summary>
    public static RemoteStorageException? Map(Exception error) =>
        error switch
        {
            RemoteStorageException => null,
            // The address check of OutboundPolicy, made while connecting.
            HttpRequestException { InnerException: RemoteStorageException refused } => refused,
            HttpRequestException or TaskCanceledException or IOException => new(
                RemoteErrorKind.Unavailable,
                "The S3 storage cannot be reached from this server now.",
                inner: error
            ),
            XmlException or FormatException => new(RemoteErrorKind.Unavailable, Unexpected, inner: error),
            _ => null,
        };

    /// <summary>The error of an answer that is not a success, from its body when it has one.</summary>
    public static async Task<RemoteStorageException> FromAnswerAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        XElement? error = null;
        if (response.RequestMessage?.Method != HttpMethod.Head)
        {
            try
            {
                error = await S3Api.ReadXmlAsync(response, MaxErrorBytes, cancellationToken);
            }
            catch (RemoteStorageException) { }
        }
        return error is null ? FromStatus(response, null) : FromError(response, error);
    }

    /// <summary>The error an <c>&lt;Error&gt;</c> element tells.</summary>
    public static RemoteStorageException FromError(HttpResponseMessage response, XElement error) =>
        FromStatus(response, error.Elements().FirstOrDefault(e => e.Name.LocalName == "Code")?.Value.Trim());

    /// <summary>The region a service names for a bucket asked in another one; null when it names none.</summary>
    public static string? RegionOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("x-amz-bucket-region", out var values) ? values.FirstOrDefault() : null;

    private static RemoteStorageException FromStatus(HttpResponseMessage response, string? code)
    {
        var status = (int)response.StatusCode;
        var (kind, said) = ByCode(code) ?? ByStatus(status);
        TimeSpan? retryAfter =
            kind == RemoteErrorKind.RateLimited || response.StatusCode == HttpStatusCode.ServiceUnavailable
                ? RetryAfter(response)
                : null;
        var shown = code is { Length: > 0 and <= 64 } && code.All(char.IsAsciiLetterOrDigit) ? code : null;
        var told = shown is null ? $"{status}" : $"{status} {shown}";
        var error = new RemoteStorageException(kind, $"The S3 storage {said} ({told}).", retryAfter);
        error.Data[CodeKey] = shown;
        error.Data[StatusKey] = status;
        return error;
    }

    /// <summary>Whether the service said the bucket is in another region than the one signed for.</summary>
    public static bool IsOtherRegion(RemoteStorageException error) =>
        error.Data[CodeKey] is "AuthorizationHeaderMalformed" or "PermanentRedirect"
        || error.Data[StatusKey] is 301 or 307;

    private const string CodeKey = "S3Code";
    private const string StatusKey = "S3Status";

    private static (RemoteErrorKind, string)? ByCode(string? code) =>
        code switch
        {
            "NoSuchKey" or "NoSuchUpload" => (RemoteErrorKind.NotFound, "has nothing there"),
            "NoSuchBucket" => (RemoteErrorKind.NotFound, "has no bucket of that name"),
            "InvalidAccessKeyId" or "SignatureDoesNotMatch" or "ExpiredToken" or "InvalidToken" => (
                RemoteErrorKind.CredentialsEnded,
                "refused the access key"
            ),
            "AccessDenied" or "AllAccessDisabled" => (RemoteErrorKind.Refused, "refused to do it"),
            "RequestTimeTooSkewed" => (RemoteErrorKind.Refused, "says this server's clock is wrong"),
            "AuthorizationHeaderMalformed" or "PermanentRedirect" or "IllegalLocationConstraintException" => (
                RemoteErrorKind.Refused,
                "holds the bucket in another region"
            ),
            "SlowDown" or "TooManyRequests" or "RequestLimitExceeded" => (RemoteErrorKind.RateLimited, "asks to wait"),
            "EntityTooLarge" or "QuotaExceeded" or "StorageFull" or "XMinioStorageFull" => (
                RemoteErrorKind.TooLarge,
                "has no room for it"
            ),
            "KeyTooLongError" => (RemoteErrorKind.InvalidName, "refused the name"),
            "PreconditionFailed" => (RemoteErrorKind.Exists, "already has an item of that name"),
            "NotImplemented" => (RemoteErrorKind.NotSupported, "can't do that"),
            "InternalError" or "ServiceUnavailable" => (RemoteErrorKind.Unavailable, "failed"),
            _ => null,
        };

    private static (RemoteErrorKind, string) ByStatus(int status) =>
        status switch
        {
            401 => (RemoteErrorKind.CredentialsEnded, "refused the access key"),
            403 => (RemoteErrorKind.Refused, "refused to do it"),
            404 or 410 => (RemoteErrorKind.NotFound, "has nothing there"),
            412 => (RemoteErrorKind.Exists, "already has an item of that name"),
            413 or 507 => (RemoteErrorKind.TooLarge, "has no room for it"),
            429 => (RemoteErrorKind.RateLimited, "asks to wait"),
            501 => (RemoteErrorKind.NotSupported, "can't do that"),
            // A bucket of another region (301, 307): never followed.
            >= 300 and < 400 => (RemoteErrorKind.Refused, "holds the bucket in another region"),
            >= 500 => (RemoteErrorKind.Unavailable, "failed"),
            _ => (RemoteErrorKind.Refused, "refused the request"),
        };

    private static TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - DateTimeOffset.UtcNow is { Ticks: > 0 } wait ? wait : TimeSpan.Zero,
            _ => null,
        };
}
