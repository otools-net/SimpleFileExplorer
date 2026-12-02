using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// Opens SFTP sessions: <see cref="SftpConnector"/> over SSH.NET; tests give an in-memory one (no SFTP server in the
/// suites, agents/docs/features/sftp.md).
/// </summary>
public interface ISftpConnector
{
    /// <summary>
    /// A session signed in with <paramref name="credentials"/>. <see cref="SftpHostKeyException"/> when the server's
    /// key is not <see cref="SftpCredentials.HostKey"/> (nothing sent to it then); a refused sign-in is
    /// <see cref="RemoteErrorKind.CredentialsEnded"/>, the rest <see cref="RemoteStorageException"/>s.
    /// </summary>
    Task<IFileServerSession> ConnectAsync(
        SftpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    );
}
