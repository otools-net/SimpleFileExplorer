using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// A WebDAV server (a NAS, a web host, Nextcloud's WebDAV address…): each person types the address of a folder, a
/// name and a password; nothing is set up on the SFE server. Called over https only, through
/// <see cref="OutboundPolicy"/> with a rule of any host whose address is checked when connecting (this computer and
/// its network only with <see cref="ConnectionOptions.AllowPrivateAddresses"/>). The password is kept with the
/// connection's protected credentials and sent as HTTP Basic authentication (agents/docs/features/webdav.md).
/// </summary>
public sealed class WebDavProvider(OutboundPolicy outbound, SpooledUploads spools) : IConnectionProvider
{
    /// <summary>The kind of WebDAV connections, as stored.</summary>
    public const string WebDavKind = "webdav";

    /// <summary>What a person types to connect.</summary>
    public static readonly SignInMethod Method = new(
        SignInKind.Password,
        [
            new("address", "Address of the folder (https://…)", SignInFieldType.Address),
            new("name", "User name"),
            new("password", "Password", SignInFieldType.Secret),
        ]
    );

    /// <inheritdoc/>
    public string Kind => WebDavKind;

    /// <inheritdoc/>
    public string Name => "WebDAV";

    /// <inheritdoc/>
    public string Icon => "globe";

    /// <summary>
    /// Uploads are taken in parts of any size, kept on the SFE server's disk until sent whole
    /// (<see cref="SpooledUploads"/>).
    /// </summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            ServerSideCopy = true,
            ServerSideMove = true,
            FolderDates = true,
            FreeSpace = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) => [Method];

    /// <summary>
    /// Checks the address and the name and password with the server (a <c>PROPFIND</c> of the folder): the grant at
    /// once, or <see cref="RemoteErrorKind.Refused"/> saying what is wrong.
    /// </summary>
    public async Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        if (start.Kind != SignInKind.Password)
            throw new RemoteStorageException(RemoteErrorKind.NotSupported, "WebDAV signs in with a password.");
        var fields = start.Fields;
        var address = WebDavCredentials.AddressOf(fields.GetValueOrDefault("address"))
            ?? throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The address must be a folder's full address, starting with https:// "
                    + "and without a name or password in it."
            );
        var name = fields.GetValueOrDefault("name")?.Trim() ?? "";
        var password = fields.GetValueOrDefault("password") ?? "";
        if (name.Length == 0 || name.Contains(':') || password.Length == 0)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Type the user name and the password.");

        var credentials = new WebDavCredentials(address.AbsoluteUri, name, password);
        await CheckAsync(credentials, start.Options, cancellationToken);
        var account = $"{name} on {address.IdnHost}";
        return new SignInStep(new ConnectionGrant(credentials.Write(), account, $"{name}@{credentials.Base}"));
    }

    /// <inheritdoc/>
    public Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    ) => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "WebDAV signs in in one step.");

    /// <inheritdoc/>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var read = WebDavCredentials.Read(credentials);
        var http = outbound.CreateClient(RuleOf(options));
        return new WebDavStorage(new WebDavApi(http, read), spools, http, rootPath);
    }

    /// <inheritdoc/>
    public Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken) =>
        Task.FromResult(
            new ProviderTest(true, "Nothing to set up: each person types their WebDAV server's address to connect.")
        );

    /// <summary>Any host, its address checked when connecting.</summary>
    public static OutboundRule RuleOf(ConnectionOptions options) =>
        new([], options.AllowPrivateAddresses, options.AllowedHosts);

    private async Task CheckAsync(
        WebDavCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        using var http = outbound.CreateClient(RuleOf(options));
        await CheckFolderAsync(new WebDavApi(http, credentials), cancellationToken);
    }

    /// <summary>
    /// The connection's address is a folder the name and password open; <see cref="RemoteErrorKind.Refused"/>
    /// saying what is wrong otherwise.
    /// </summary>
    internal static async Task CheckFolderAsync(WebDavApi api, CancellationToken cancellationToken)
    {
        List<WebDavEntry>? found;
        try
        {
            found = await api.PropFindAsync("", 0, cancellationToken);
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.CredentialsEnded)
        {
            throw new RemoteStorageException(RemoteErrorKind.Refused, "The server refused the name or password.");
        }
        if (found?.FirstOrDefault(e => e.Path.Length == 0) is not { } top)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "The server has no folder at that address.");
        if (!top.IsFolder)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "That address is a file's, not a folder's.");
    }
}
