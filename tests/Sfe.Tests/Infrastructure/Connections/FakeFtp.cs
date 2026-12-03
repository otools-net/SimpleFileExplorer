using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.Ftp;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// An FTP server's sign-in in memory (<see cref="IFtpConnector"/>): a certificate this computer doesn't trust
/// (<see cref="Fingerprint"/>; <see cref="Trusted"/> makes it one it trusts), TLS offered or not
/// (<see cref="OffersTls"/>), the account <see cref="Name"/> with <see cref="Password"/>; its files are
/// <see cref="Server"/>. No test calls a real FTP server (<c>FtpLiveTests</c> do, outside the suites).
/// </summary>
public sealed class FakeFtp : IFtpConnector
{
    public const string Name = "ann";
    public const string Password = "pass word:1";
    public const string Fingerprint = "SHA256:" + "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    public FakeFileServer Server { get; } = new();

    /// <summary>The certificate the server shows (another one after it is replaced).</summary>
    public string ServerFingerprint { get; set; } = Fingerprint;

    /// <summary>This computer trusts the server's certificate (one from an authority, for the name typed).</summary>
    public bool Trusted { get; set; }

    /// <summary>The server answers <c>AUTH TLS</c>.</summary>
    public bool OffersTls { get; set; } = true;

    /// <summary>The credentials of each connection asked, in order.</summary>
    public List<FtpCredentials> Connects { get; } = [];

    /// <summary>The options of the last connection asked.</summary>
    public ConnectionOptions? Options { get; private set; }

    /// <summary>The credentials SFE keeps for this server (<see cref="FtpCredentials.Write"/>'s).</summary>
    public static string Credentials(string folder = FakeFileServer.HomeFolder) =>
        new FtpCredentials
        {
            Host = "nas.example",
            Name = Name,
            Password = Password,
            Certificate = Fingerprint,
            Folder = folder,
        }.Write();

    public Task<IFileServerSession> ConnectAsync(
        FtpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        Connects.Add(credentials);
        Options = options;
        if (credentials.Security != FtpSecurity.Plain)
        {
            if (!OffersTls)
                throw new RemoteStorageException(RemoteErrorKind.Refused, FtpErrors.NoTls);
            if (!Trusted && credentials.Certificate != ServerFingerprint)
                throw new FtpCertificateException(ServerFingerprint);
        }
        if (credentials.Name != Name || credentials.Password != Password)
            throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The FTP server refused the sign-in.");
        return Task.FromResult<IFileServerSession>(new FakeFileServerSession(Server));
    }
}
