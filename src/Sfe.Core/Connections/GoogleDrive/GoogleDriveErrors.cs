using System.Net;
using System.Text.Json;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Drive's and Google's sign-in errors as one <see cref="RemoteStorageException"/>
/// (agents/docs/features/google-drive.md). The messages name no token, code or address.
/// </summary>
internal static class GoogleDriveErrors
{
    /// <summary>A failure to reach Google or to read its answer; null when it is not one.</summary>
    public static RemoteStorageException? Map(Exception error) =>
        error switch
        {
            RemoteStorageException => null,
            HttpRequestException or TaskCanceledException or IOException => new(
                RemoteErrorKind.Unavailable,
                "Google Drive cannot be reached from this server now.",
                inner: error
            ),
            // An answer of another shape: a proxy's page, a cut answer.
            JsonException or NotSupportedException => new(
                RemoteErrorKind.Unavailable,
                "Google Drive answered something unexpected.",
                inner: error
            ),
            _ => null,
        };

    /// <summary>The error of an answer of the API that is not a success, read from its status and reason.</summary>
    public static RemoteStorageException FromAnswer(HttpResponseMessage response, string body)
    {
        var reason = ReasonOf(body);
        var status = response.StatusCode;
        var kind = (status, reason) switch
        {
            (HttpStatusCode.Unauthorized, _) => RemoteErrorKind.CredentialsEnded,
            (HttpStatusCode.TooManyRequests, _) => RemoteErrorKind.RateLimited,
            (_, "rateLimitExceeded" or "userRateLimitExceeded") => RemoteErrorKind.RateLimited,
            (_, "storageQuotaExceeded" or "teamDriveFileLimitExceeded") => RemoteErrorKind.TooLarge,
            (HttpStatusCode.NotFound, _) => RemoteErrorKind.NotFound,
            (HttpStatusCode.Forbidden or HttpStatusCode.BadRequest or HttpStatusCode.RequestedRangeNotSatisfiable, _) =>
                RemoteErrorKind.Refused,
            _ => RemoteErrorKind.Unavailable,
        };
        TimeSpan? retryAfter = kind == RemoteErrorKind.RateLimited ? RetryAfter(response) : null;
        var said = reason is null ? $"{(int)status}" : $"{(int)status} {reason}";
        return new RemoteStorageException(kind, $"Google Drive answered {said}.", retryAfter);
    }

    /// <summary>The token endpoint's refusal: a sign-in ended or refused, or the app's settings refused.</summary>
    public static RemoteStorageException FromTokenAnswer(HttpResponseMessage response, string? error) =>
        error switch
        {
            "invalid_grant" => new(RemoteErrorKind.CredentialsEnded, "Google refused the sign-in."),
            // The app's settings, not the account's sign-in: every connection of the kind fails alike.
            "invalid_client" or "unauthorized_client" => new(
                RemoteErrorKind.Refused,
                "Google refused the app's client ID or secret."
            ),
            _ when (int)response.StatusCode >= 500 => new(
                RemoteErrorKind.Unavailable,
                "Google's sign-in cannot be reached from this server now."
            ),
            _ => new(RemoteErrorKind.Refused, $"Google refused the sign-in ({error ?? "no reason given"})."),
        };

    private static string? ReasonOf(string body)
    {
        try
        {
            var answer = JsonSerializer.Deserialize<DriveErrorAnswer>(body, GoogleDriveApi.Json);
            return answer?.Error?.Errors?.FirstOrDefault()?.Reason;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static TimeSpan RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero ? delta : TimeSpan.FromSeconds(1);
}
