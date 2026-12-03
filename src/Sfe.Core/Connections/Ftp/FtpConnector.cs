using System.Net;
using System.Net.Sockets;
using FluentFTP;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// Opens FTP sessions with FluentFTP. The host is resolved by SFE and checked as for every address typed by a person
/// (<see cref="OutboundPolicy.AddressesOfAsync"/>), then FluentFTP connects to that address. TLS unless the person
/// chose plain FTP; the certificate is checked for the name typed (or is the one accepted) before the name and password
/// are sent. Data connections go to the control connection's address (<c>EPSV</c>, else <c>PASV</c> with the address
/// it tells ignored): a server can't send SFE elsewhere. Timeouts are <see cref="OutboundPolicy"/>'s.
/// </summary>
public sealed class FtpConnector : IFtpConnector
{
    /// <inheritdoc/>
    public async Task<IFileServerSession> ConnectAsync(
        FtpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        OutboundPolicy.CheckTypedHost(credentials.Host, options);
        var addresses = await OutboundPolicy.AddressesOfAsync(
            credentials.Host,
            options.AllowPrivateAddresses,
            cancellationToken
        );
        for (var next = 0; ; next++)
        {
            try
            {
                return await ConnectToAsync(addresses[next], credentials, cancellationToken);
            }
            catch (RemoteStorageException error) when (Unreached(error) && next + 1 < addresses.Count)
            {
                // A name with an address that doesn't answer (IPv6 without a route): the next one.
            }
        }
    }

    /// <summary>A session at one of the host's addresses.</summary>
    private static async Task<IFileServerSession> ConnectToAsync(
        IPAddress address,
        FtpCredentials credentials,
        CancellationToken cancellationToken
    )
    {
        var client = new AsyncFtpClient(
            address.ToString(),
            credentials.Name,
            credentials.Password,
            credentials.Port,
            ConfigOf(credentials.Security)
        );
        string? refused = null;
        client.ValidateCertificate += (_, check) =>
        {
            var fingerprint = FtpCertificates.FingerprintOf(check.Certificate);
            var names = FtpCertificates.Names(check.Certificate, credentials.Host);
            check.Accept = FtpCertificates.Trusts(check.PolicyErrors, names, fingerprint, credentials.Certificate);
            if (!check.Accept)
                refused = fingerprint;
        };
        try
        {
            await FtpErrors.RunAsync(() => client.Connect(cancellationToken));
            // EPSV names a port only; PASVEX takes PASV's port and ignores the address it tells.
            client.Config.DataConnectionType = client.HasFeature(FtpCapability.EPSV)
                ? FtpDataConnectionType.EPSV
                : FtpDataConnectionType.PASVEX;
            var home = await FtpErrors.RunAsync(() => client.GetWorkingDirectory(cancellationToken));
            return new FtpSession(client, home);
        }
        catch (Exception error)
        {
            await client.DisposeAsync();
            if (refused is not null && error is not OperationCanceledException)
                throw new FtpCertificateException(refused);
            throw;
        }
    }

    private static FtpConfig ConfigOf(FtpSecurity security)
    {
        var connect = (int)OutboundPolicy.ConnectTimeout.TotalMilliseconds;
        var answer = (int)OutboundPolicy.AnswerTimeout.TotalMilliseconds;
        return new FtpConfig
        {
            EncryptionMode = security switch
            {
                FtpSecurity.Implicit => FtpEncryptionMode.Implicit,
                FtpSecurity.Plain => FtpEncryptionMode.None,
                _ => FtpEncryptionMode.Explicit,
            },
            DataConnectionEncryption = security != FtpSecurity.Plain,
            DataConnectionType = FtpDataConnectionType.PASVEX,
            ConnectTimeout = connect,
            ReadTimeout = answer,
            DataConnectionConnectTimeout = connect,
            DataConnectionReadTimeout = answer,
            // RecoveringSession opens a new session when one is lost: FluentFTP must not do it behind it.
            SelfConnectMode = FtpSelfConnectMode.Never,
            SanitizeMode = FtpSanitize.Throw,
            // FTP sends names as they are, never URL-decoded: "50% off" is a name, not an attack.
            SanitizeUrlEncoding = false,
            SocketKeepAlive = true,
            // Dates as the server tells them in UTC (MLSD, MDTM, MFMT are UTC by their standard).
            TimeConversion = FtpDate.UTC,
        };
    }

    private static bool Unreached(RemoteStorageException error) =>
        error.Kind == RemoteErrorKind.Unavailable && error.InnerException is SocketException or TimeoutException;
}
