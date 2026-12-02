using System.Security.Cryptography;
using System.Text;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// An FTP server (a NAS, a web host…), secure (FTPS: TLS asked for, or from the first byte with <c>ftps://</c>) unless
/// the person ticks plain FTP: each person types its address, a name and a password; nothing is set up on the SFE
/// server. A certificate this computer doesn't trust is shown on the first try and asked back in "Server's
/// certificate", kept with the connection, and compared before anything is sent afterwards. Its files through
/// <see cref="FileServerStorage"/>, over sessions kept open and reused (<see cref="FileServerSessionPool"/>, one
/// command at a time each, <see cref="ConnectionOptions.SessionsPerServer"/> at most per account) and opened again when
/// lost during an operation (<see cref="RecoveringSession"/>) (agents/docs/features/ftp.md).
/// </summary>
public sealed class FtpProvider(IFtpConnector connector) : IConnectionProvider, IAsyncDisposable
{
    /// <summary>The kind of FTP connections, as stored.</summary>
    public const string FtpKind = "ftp";

    /// <summary>Operations one session serves at once: FTP's control connection takes one command at a time.</summary>
    public const int OperationsPerSession = 1;

    private readonly FileServerSessionPool _pool = new(OperationsPerSession);

    private const string ServerName = "FTP server";

    /// <summary>A name and password; plain FTP only when ticked.</summary>
    public static readonly SignInMethod PasswordMethod = new(
        SignInKind.Password,
        [
            new(
                "address",
                "Server (name or address, with :port when not 21, and /folder; ftps:// for port 990)",
                SignInFieldType.Address
            ),
            new("name", "User name"),
            new("password", "Password", SignInFieldType.Secret),
            new("certificate", "Server's certificate (SHA256:…; asked only when this computer doesn't trust it)"),
            new("plain", "Plain FTP, not secure: the password and files are sent as they are", SignInFieldType.Check),
        ]
    );

    /// <inheritdoc/>
    public string Kind => FtpKind;

    /// <inheritdoc/>
    public string Name => "FTP";

    /// <inheritdoc/>
    public string Icon => "storage";

    /// <summary>Uploads go to the server as they come; moves are renames; no copies, hashes, trash or space.</summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            ServerSideMove = true,
            FolderDates = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) => [PasswordMethod];

    /// <summary>
    /// Connects with what was typed: the grant at once when the certificate is trusted (or the one typed) and the
    /// server takes the name and password, else <see cref="RemoteErrorKind.Refused"/> saying what to do.
    /// </summary>
    public async Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        var credentials = FtpSignIn.CredentialsOf(start);
        await using var session = await SignInAsync(credentials, start.Options, cancellationToken);
        var folder = await FileServerSignIn.FolderAsync(session, credentials.Folder, cancellationToken);
        var kept = credentials with { Folder = folder };
        var address = new FtpAddress(kept.Host, kept.Port, null, kept.Security == FtpSecurity.Implicit);
        var grant = new ConnectionGrant(
            kept.Write(),
            $"{kept.Name} on {address.Shown}",
            $"{kept.Name}@{address.Shown}"
        );
        return new SignInStep(grant);
    }

    /// <inheritdoc/>
    public Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    ) => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "FTP signs in in one step.");

    /// <inheritdoc/>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var read = FtpCredentials.Read(credentials);
        var account = new FileServerAccount(
            $"{read.Name}@{read.Host}:{read.Port}",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(credentials))),
            Math.Max(1, options.SessionsPerServer)
        );
        var session = new RecoveringSession(_pool, account, token => ConnectAsync(read, options, token));
        return new FileServerStorage(
            _ => Task.FromResult<IFileServerSession>(session),
            read.Folder ?? "/",
            rootPath,
            ServerName
        );
    }

    /// <summary>Closes the sessions kept open (the server stopping).</summary>
    public ValueTask DisposeAsync() => _pool.DisposeAsync();

    /// <inheritdoc/>
    public Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken) =>
        Task.FromResult(
            new ProviderTest(true, "Nothing to set up: each person types their FTP server's address to connect.")
        );

    /// <summary>A session for the sign-in: the certificate shown when it isn't trusted nor the one typed.</summary>
    private async Task<IFileServerSession> SignInAsync(
        FtpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await connector.ConnectAsync(credentials, options, cancellationToken);
        }
        catch (FtpCertificateException certificate)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                FtpCertificates.Unchecked(credentials.Certificate, certificate.Seen)
            );
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.CredentialsEnded)
        {
            throw new RemoteStorageException(RemoteErrorKind.Refused, FtpSignIn.RefusedProblem);
        }
    }

    /// <summary>A session of a connection: its sign-in ended when the certificate changed (and isn't trusted).
    /// </summary>
    private async Task<IFileServerSession> ConnectAsync(
        FtpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await connector.ConnectAsync(credentials, options, cancellationToken);
        }
        catch (FtpCertificateException)
        {
            throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, FtpCertificates.Changed);
        }
    }
}
