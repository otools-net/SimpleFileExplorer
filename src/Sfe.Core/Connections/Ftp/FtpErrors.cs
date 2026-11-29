using System.Net.Sockets;
using System.Security.Authentication;
using FluentFTP;
using FluentFTP.Exceptions;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// FluentFTP's failures as one <see cref="RemoteStorageException"/>. Messages name what happened, never the address,
/// name or password; the server's own words are kept for the refusals it explains (<c>550 Permission denied</c>).
/// </summary>
internal static class FtpErrors
{
    /// <summary>The failure as SFE tells it; null for a cancellation (it goes on as it is).</summary>
    public static RemoteStorageException? Map(Exception error) =>
        error switch
        {
            OperationCanceledException => null,
            RemoteStorageException known => known,
            FtpAuthenticationException => new(
                RemoteErrorKind.CredentialsEnded,
                "The FTP server refused the sign-in.",
                inner: error
            ),
            FtpSecurityNotAvailableException => new(RemoteErrorKind.Refused, NoTls, inner: error),
            FtpCommandException command => OfReply(command.CompletionCode, command.Message, error),
            FtpSanitizeException => new(
                RemoteErrorKind.Refused,
                "That name can't be sent to an FTP server.",
                inner: error
            ),
            TimeoutException => new(
                RemoteErrorKind.Unavailable,
                "The FTP server did not answer in time.",
                inner: error
            ),
            AuthenticationException => new(
                RemoteErrorKind.Unavailable,
                "The secure connection (TLS) with the FTP server failed.",
                inner: error
            ),
            FtpMissingSocketException or SocketException or IOException or ObjectDisposedException => Unreachable(
                error
            ),
            FtpException when error.InnerException is { } inner && Map(inner) is { } mapped => mapped,
            FtpException => new(RemoteErrorKind.Refused, $"The FTP server refused it: {error.Message}", inner: error),
            _ => null,
        };

    /// <summary>A reply that isn't a success, as SFE tells it.</summary>
    public static RemoteStorageException OfReply(FtpReply reply) =>
        OfReply(reply.Code, string.IsNullOrEmpty(reply.ErrorMessage) ? reply.Message : reply.ErrorMessage, null);

    /// <summary>The server's words kept: a 550 alone can mean missing or forbidden.</summary>
    private static RemoteStorageException OfReply(string? code, string? text, Exception? inner)
    {
        var said = string.IsNullOrWhiteSpace(text) ? code ?? "" : text.Trim();
        return code switch
        {
            "530" => new(RemoteErrorKind.CredentialsEnded, "The FTP server refused the sign-in.", inner: inner),
            "421" or "425" or "426" => new(
                RemoteErrorKind.Unavailable,
                $"The FTP server closed the connection: {said}",
                inner: inner
            ),
            "550" or "450" when Missing(said) => new(
                RemoteErrorKind.NotFound,
                "No such file or folder on the FTP server.",
                inner: inner
            ),
            "452" or "552" => new(RemoteErrorKind.Refused, $"The FTP server has no room for it: {said}", inner: inner),
            _ => new(RemoteErrorKind.Refused, $"The FTP server refused it: {said}", inner: inner),
        };
    }

    /// <summary>Runs one call to the server, its failures mapped.</summary>
    public static async Task<T> RunAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception error) when (Map(error) is { } mapped && !ReferenceEquals(mapped, error))
        {
            throw mapped;
        }
    }

    /// <inheritdoc cref="RunAsync{T}"/>
    public static Task RunAsync(Func<Task> call) =>
        RunAsync(async () =>
        {
            await call();
            return true;
        });

    public const string NoTls =
        "The FTP server doesn't offer a secure connection (TLS). Tick “Plain FTP” only if it is on a network you "
        + "trust: the password and files would be sent as they are.";

    private static bool Missing(string said) =>
        said.Contains("no such", StringComparison.OrdinalIgnoreCase)
        || said.Contains("not found", StringComparison.OrdinalIgnoreCase)
        || said.Contains("not exist", StringComparison.OrdinalIgnoreCase)
        || said.Contains("doesn't exist", StringComparison.OrdinalIgnoreCase)
        || said.Contains("can't check for file existence", StringComparison.OrdinalIgnoreCase);

    private static RemoteStorageException Unreachable(Exception error) =>
        new(RemoteErrorKind.Unavailable, "The FTP server can't be reached, or it closed the connection.", inner: error);
}
