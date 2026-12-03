using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// An SFTP server's sign-in in memory (<see cref="ISftpConnector"/>): its key (<see cref="Fingerprint"/>), the account
/// <see cref="Name"/> with <see cref="Password"/> or the private key <see cref="Key"/>; its files are
/// <see cref="Server"/>. No test calls a real SFTP server (<c>SftpLiveTests</c> do, outside the suites).
/// </summary>
public sealed class FakeSftp : ISftpConnector
{
    public const string Name = "ann";
    public const string Password = "pass word:1";
    public const string Fingerprint = "q4Tm0dHk8x2Yb7cE9fLwR1sVnJ3pZaUoGiK5eD6yXhQ";
    public const string Shown = "ssh-ed25519 SHA256:" + Fingerprint;

    /// <summary>
    /// A private key as <c>ssh-keygen</c> writes it (not a real one: the fake compares texts), with LF line breaks as
    /// <see cref="Otools.Net.Sfe.Core.Connections.Sftp.SftpKeys"/> makes them: a raw literal takes the source file's,
    /// CRLF in a Windows checkout with <c>core.autocrlf</c>.
    /// </summary>
    public static readonly string Key = """
        -----BEGIN OPENSSH PRIVATE KEY-----
        b3BlbnNzaC1rZXktdjEAAAAABG5vbmUAAAAEbm9uZQAAAAAAAAABAAAAMwAAAAtz
        c2gtZWQyNTUxOQAAACDfakefakefakefakefakefakefakefakefakefakefakeA
        AAAA==
        -----END OPENSSH PRIVATE KEY-----

        """.ReplaceLineEndings("\n");

    public FakeFileServer Server { get; } = new();

    /// <summary>The server shows this fingerprint (another one after a change of key).</summary>
    public string ServerFingerprint { get; set; } = Fingerprint;

    /// <summary>The credentials of each connection asked, in order.</summary>
    public List<SftpCredentials> Connects { get; } = [];

    /// <summary>The sessions opened, in order.</summary>
    public List<FakeFileServerSession> Sessions { get; } = [];

    /// <summary>The options of the last connection asked.</summary>
    public ConnectionOptions? Options { get; private set; }

    /// <summary>The credentials SFE keeps for this server (<see cref="SftpCredentials.Write"/>'s).</summary>
    public static string Credentials(string folder = FakeFileServer.HomeFolder) =>
        new SftpCredentials
        {
            Host = "nas.example",
            Name = Name,
            Password = Password,
            HostKey = SftpHostKeys.Prefix + Fingerprint,
            Folder = folder,
        }.Write();

    public Task<IFileServerSession> ConnectAsync(
        SftpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        Connects.Add(credentials);
        Options = options;
        if (credentials.Host == "unreachable.example")
            throw new RemoteStorageException(RemoteErrorKind.Unavailable, "The SFTP server can't be reached.");
        if (!SftpHostKeys.Matches(credentials.HostKey, ServerFingerprint))
            throw new SftpHostKeyException("ssh-ed25519 SHA256:" + ServerFingerprint);
        var signedIn = credentials.Name == Name && (credentials.Password == Password || credentials.Key == Key);
        if (!signedIn)
            throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "The SFTP server refused the sign-in.");
        var session = new FakeFileServerSession(Server);
        Sessions.Add(session);
        return Task.FromResult<IFileServerSession>(session);
    }
}
