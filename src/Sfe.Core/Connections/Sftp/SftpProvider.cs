using System.Security.Cryptography;
using System.Text;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// An SFTP server (a NAS, a computer running OpenSSH…): each person types its address, a name and a password or a
/// private key; nothing is set up on the SFE server. The server's key is checked by the person on the first try (the
/// sign-in shows it and asks it back in "Server's key"), kept with the connection, and compared before anything is
/// sent to it afterwards. Its files through <see cref="FileServerStorage"/>, over sessions kept open and reused
/// (<see cref="FileServerSessionPool"/>, <see cref="ConnectionOptions.SessionsPerServer"/> at most per account) and
/// opened again when lost during an operation (<see cref="RecoveringSession"/>) (agents/docs/features/sftp.md).
/// </summary>
public sealed class SftpProvider(ISftpConnector connector) : IConnectionProvider, IAsyncDisposable
{
    /// <summary>The kind of SFTP connections, as stored.</summary>
    public const string SftpKind = "sftp";

    /// <summary>Operations one session serves at once: SFTP runs many over one connection.</summary>
    public const int OperationsPerSession = 16;

    private readonly FileServerSessionPool _pool = new(OperationsPerSession);

    private const string ServerName = "SFTP server";

    private static readonly SignInField Address = new(
        "address",
        "Server (name or address, with :port when not 22, and /folder)",
        SignInFieldType.Address
    );

    private static readonly SignInField HostKey = new("hostKey", "Server's key (SHA256:…; shown on the first try)");

    /// <summary>A name and password.</summary>
    public static readonly SignInMethod PasswordMethod = new(
        SignInKind.Password,
        [Address, new("name", "User name"), new("password", "Password", SignInFieldType.Secret), HostKey]
    );

    /// <summary>A name and private key.</summary>
    public static readonly SignInMethod KeyMethod = new(
        SignInKind.Key,
        [
            Address,
            new("name", "User name"),
            new("key", "Private key (paste all of it)", SignInFieldType.Secret),
            new("passphrase", "Passphrase of the key, if it has one", SignInFieldType.Secret),
            HostKey,
        ]
    );

    /// <inheritdoc/>
    public string Kind => SftpKind;

    /// <inheritdoc/>
    public string Name => "SFTP";

    /// <inheritdoc/>
    public string Icon => "storage";

    /// <summary>Uploads go to the server as they come; moves are renames; no copies, hashes or trash.</summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            ServerSideMove = true,
            FolderDates = true,
            FreeSpace = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) => [PasswordMethod, KeyMethod];

    /// <summary>
    /// Connects with what was typed: the grant at once when the server's key is the one typed and the server takes
    /// the name and password or key, else <see cref="RemoteErrorKind.Refused"/> saying what to do (the key it shows).
    /// </summary>
    public async Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        var credentials = SftpSignIn.CredentialsOf(start);
        await using var session = await SignInAsync(credentials, start.Options, cancellationToken);
        var folder = await FileServerSignIn.FolderAsync(session, credentials.Folder, cancellationToken);
        var kept = credentials with { Folder = folder };
        var address = new SftpAddress(kept.Host, kept.Port, null);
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
    ) => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "SFTP signs in in one step.");

    /// <inheritdoc/>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var read = SftpCredentials.Read(credentials);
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
            new ProviderTest(true, "Nothing to set up: each person types their SFTP server's address to connect.")
        );

    /// <summary>A session for the sign-in: the server's key shown when it isn't the one typed.</summary>
    private async Task<IFileServerSession> SignInAsync(
        SftpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await connector.ConnectAsync(credentials, options, cancellationToken);
        }
        catch (SftpHostKeyException key)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                SftpHostKeys.Unchecked(credentials.HostKey, key.Seen)
            );
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.CredentialsEnded)
        {
            throw new RemoteStorageException(RemoteErrorKind.Refused, SftpSignIn.RefusedProblem);
        }
    }

    /// <summary>A session of a connection: its sign-in ended when the server's key changed.</summary>
    private async Task<IFileServerSession> ConnectAsync(
        SftpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await connector.ConnectAsync(credentials, options, cancellationToken);
        }
        catch (SftpHostKeyException)
        {
            throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, SftpHostKeys.Changed);
        }
    }
}
