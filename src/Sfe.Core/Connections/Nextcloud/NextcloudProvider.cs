using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Nextcloud;

/// <summary>
/// A Nextcloud (agents/docs/features/nextcloud.md): each person types the server's address, their user name and an
/// app password; nothing is set up on the SFE server. Its files are reached by WebDAV (<see cref="WebDavStorage"/>,
/// as <see cref="WebDavProvider"/>'s, same address rules), with what Nextcloud adds: ids kept across renames,
/// permissions (items shared for viewing only), previews, and its trash (a delete goes there).
/// </summary>
public sealed class NextcloudProvider(OutboundPolicy outbound, SpooledUploads spools) : IConnectionProvider
{
    /// <summary>The kind of Nextcloud connections, as stored.</summary>
    public const string NextcloudKind = "nextcloud";

    /// <summary>What a person types to connect.</summary>
    public static readonly SignInMethod Method = new(
        SignInKind.Password,
        [
            new("address", "Address of the Nextcloud (https://…)", SignInFieldType.Address),
            new("name", "User name"),
            new("password", "App password", SignInFieldType.Secret),
        ]
    );

    /// <inheritdoc/>
    public string Kind => NextcloudKind;

    /// <inheritdoc/>
    public string Name => "Nextcloud";

    /// <inheritdoc/>
    public string Icon => "globe";

    /// <summary>WebDAV's, with previews, its trash and items it refuses to change.</summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            ServerSideCopy = true,
            ServerSideMove = true,
            FolderDates = true,
            FreeSpace = true,
            Thumbnails = true,
            OwnTrash = true,
            ReadOnlyItems = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) => [Method];

    /// <summary>
    /// Finds the account (its id) and its files' folder with the name and password: the grant at once, or
    /// <see cref="RemoteErrorKind.Refused"/> saying what is wrong.
    /// </summary>
    public async Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        if (start.Kind != SignInKind.Password)
            throw new RemoteStorageException(RemoteErrorKind.NotSupported, "Nextcloud signs in with a password.");
        var fields = start.Fields;
        var server = NextcloudAccount.ServerOf(fields.GetValueOrDefault("address"))
            ?? throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The address must be the Nextcloud's full address, starting with https:// "
                    + "and without a name or password in it."
            );
        var name = fields.GetValueOrDefault("name")?.Trim() ?? "";
        var password = fields.GetValueOrDefault("password") ?? "";
        if (name.Length == 0 || name.Contains(':') || password.Length == 0)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Type the user name and the app password.");

        using var http = outbound.CreateClient(WebDavProvider.RuleOf(start.Options));
        var signIn = new WebDavCredentials(server.AbsoluteUri, name, password, server.AbsoluteUri);
        var (id, shown) = await NextcloudAccount.UserAsync(new WebDavApi(http, signIn), server, cancellationToken);
        var credentials = signIn with { Address = NextcloudAccount.FilesOf(server, id).AbsoluteUri };
        await WebDavProvider.CheckFolderAsync(new WebDavApi(http, credentials), cancellationToken);
        var account = $"{shown} on {server.IdnHost}";
        return new SignInStep(new ConnectionGrant(credentials.Write(), account, $"{id}@{server.AbsoluteUri}"));
    }

    /// <inheritdoc/>
    public Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    ) => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "Nextcloud signs in in one step.");

    /// <inheritdoc/>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var read = WebDavCredentials.Read(credentials);
        if (read.Server is not { } server)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.CredentialsEnded,
                "The connection's sign-in can't be read."
            );
        }

        var http = outbound.CreateClient(WebDavProvider.RuleOf(options));
        var api = new WebDavApi(http, read);
        return new WebDavStorage(api, spools, http, rootPath, new NextcloudPreviews(api, new Uri(server)));
    }

    /// <inheritdoc/>
    public Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken) =>
        Task.FromResult(
            new ProviderTest(
                true,
                "Nothing to set up: each person types their Nextcloud's address and an app password to connect."
            )
        );
}
