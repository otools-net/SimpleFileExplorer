using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// Opens FTP sessions: <see cref="FtpConnector"/> over FluentFTP; tests give an in-memory one (no FTP server in the
/// suites, agents/docs/features/ftp.md).
/// </summary>
public interface IFtpConnector
{
    /// <summary>
    /// A session signed in with <paramref name="credentials"/>. <see cref="FtpCertificateException"/> when the server's
    /// certificate is neither trusted nor <see cref="FtpCredentials.Certificate"/> (nothing sent to it then); a
    /// refused sign-in is <see cref="RemoteErrorKind.CredentialsEnded"/>, the rest
    /// <see cref="RemoteStorageException"/>s.
    /// </summary>
    Task<IFileServerSession> ConnectAsync(
        FtpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    );
}
