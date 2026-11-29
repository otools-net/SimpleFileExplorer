using System.Net.Sockets;
using Renci.SshNet.Common;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// SSH.NET's failures as one <see cref="RemoteStorageException"/>. Messages name what happened, never the address,
/// name, password or key.
/// </summary>
internal static class SftpErrors
{
    /// <summary>The failure as SFE tells it; null for a cancellation (it goes on as it is).</summary>
    public static RemoteStorageException? Map(Exception error) =>
        error switch
        {
            OperationCanceledException => null,
            RemoteStorageException known => known,
            SftpPathNotFoundException => new(
                RemoteErrorKind.NotFound,
                "No such file or folder on the SFTP server.",
                inner: error
            ),
            SftpPermissionDeniedException => new(
                RemoteErrorKind.Refused,
                "The SFTP server refused it (permissions).",
                inner: error
            ),
            SshAuthenticationException => new(
                RemoteErrorKind.CredentialsEnded,
                "The SFTP server refused the sign-in.",
                inner: error
            ),
            SftpException => new(RemoteErrorKind.Refused, $"The SFTP server refused it: {error.Message}", inner: error),
            SshOperationTimeoutException => new(
                RemoteErrorKind.Unavailable,
                "The SFTP server did not answer in time.",
                inner: error
            ),
            SshException or SocketException or IOException or ObjectDisposedException => Unreachable(error),
            _ => null,
        };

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

    private static RemoteStorageException Unreachable(Exception error) =>
        new(
            RemoteErrorKind.Unavailable,
            "The SFTP server can't be reached, or it closed the connection.",
            inner: error
        );
}
