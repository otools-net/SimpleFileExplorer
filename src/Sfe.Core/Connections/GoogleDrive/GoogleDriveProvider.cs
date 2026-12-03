using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Google Drive, through the app whoever runs the server registered at Google Cloud (<see cref="App"/>: a web
/// application's client ID and secret): signs in with OAuth and PKCE by the redirect (Google shows no code to copy).
/// The account's whole Drive: My Drive and its shared drives (<see cref="DrivePaths"/>). Every call leaves through
/// <see cref="OutboundPolicy"/> with Google's hosts only (agents/docs/features/google-drive.md).
/// </summary>
public sealed class GoogleDriveProvider(OutboundPolicy outbound, ProviderSecrets secrets, TimeProvider? clock = null)
    : IConnectionProvider
{
    /// <summary>The kind of Google Drive connections, as stored.</summary>
    public const string GoogleDriveKind = "google-drive";

    /// <summary>
    /// The OAuth client registered at Google Cloud: its ID (public: it is in the address the browser is sent to) and
    /// its secret, which Google's token endpoint always asks for. Without both, Google Drive is not offered.
    /// </summary>
    public static readonly ProviderApp App = new(
        GoogleDriveKind,
        [
            new(
                "clientId",
                "Client ID",
                "The client ID of the OAuth client (a web application) you made in Google Cloud's console. "
                    + "Empty: Google Drive isn't offered.",
                @"[0-9]{1,30}-[a-z0-9]{1,64}\.apps\.googleusercontent\.com",
                "A client ID ends in .apps.googleusercontent.com, as Google Cloud shows it."
            ),
        ],
        "clientSecret",
        SecretRequired: true
    );

    /// <summary>
    /// What the server calls: the token endpoint, the API, and the hosts of thumbnail links. The browser alone goes
    /// to the consent page.
    /// </summary>
    public static readonly OutboundRule Rule = new([
        "oauth2.googleapis.com",
        "www.googleapis.com",
        "*.googleusercontent.com",
    ]);

    private readonly GoogleAccessTokens _tokens = new(clock ?? TimeProvider.System);
    private readonly DriveFolderIds _folders = new(clock ?? TimeProvider.System);

    /// <inheritdoc/>
    public string Kind => GoogleDriveKind;

    /// <inheritdoc/>
    public string Name => "Google Drive";

    /// <inheritdoc/>
    public string Icon => "globe";

    ProviderApp? IConnectionProvider.App => App;

    /// <summary>
    /// Upload parts are multiples of 256 KiB (<see cref="DriveUploads.PartMultiple"/>) but for the last: so is the
    /// largest. Thumbnails one by one (no batch at Drive).
    /// </summary>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            MaxUploadPart = 16 * 1024 * 1024,
            ServerSideCopy = true,
            ServerSideMove = true,
            Thumbnails = true,
            ChangeCursor = true,
            ContentHash = "md5",
            OwnTrash = true,
            UniqueNames = false,
            FolderDates = true,
            FreeSpace = true,
            ReadOnlyItems = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) =>
        Client(options) is null ? [] : [new(SignInKind.OAuthRedirect, [])];

    /// <inheritdoc/>
    public Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        if (start.Kind != SignInKind.OAuthRedirect)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.NotSupported,
                "Google Drive signs in by the redirect only."
            );
        }

        var returnAddress = start.ReturnAddress
            ?? throw new RemoteStorageException(RemoteErrorKind.Refused, "No return address.");
        var verifier = GoogleOAuth.NewVerifier();
        var address = GoogleOAuth.AuthorizeAddress(Configured(start.Options).Id, returnAddress, start.State, verifier);
        return Task.FromResult(new SignInStep(null, address, verifier, []));
    }

    /// <inheritdoc/>
    public async Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    )
    {
        var code = completion.Fields.GetValueOrDefault("code")?.Trim();
        if (string.IsNullOrEmpty(code) || completion.Pending is null || completion.ReturnAddress is null)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "No code from Google.");

        using var http = outbound.CreateClient(Rule);
        var app = Configured(completion.Options);
        var back = new GoogleCodeReturn(code, completion.ReturnAddress, completion.Pending);
        var tokens = await GoogleOAuth.ExchangeCodeAsync(http, app, back, cancellationToken);
        if (string.IsNullOrEmpty(tokens.RefreshToken) || string.IsNullOrEmpty(tokens.AccessToken))
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Google gave no lasting sign-in.");

        var api = new GoogleDriveApi(http, (_, _) => Task.FromResult(tokens.AccessToken));
        var user = (await api.AboutAsync("user(emailAddress,permissionId,displayName)", cancellationToken)).User;
        var account = user?.EmailAddress ?? user?.DisplayName ?? "Google account";
        return new ConnectionGrant(tokens.RefreshToken, account, user?.PermissionId);
    }

    /// <summary>
    /// The files, with access tokens fetched from the refresh token (<paramref name="credentials"/>) and kept for
    /// the whole server; a refused refresh is <see cref="RemoteErrorKind.CredentialsEnded"/> at the first call.
    /// </summary>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var http = outbound.CreateClient(Rule);
        var app = Configured(options);
        var api = new GoogleDriveApi(http, (fresh, cancellationToken) =>
        {
            if (fresh)
                _tokens.Forget(credentials);
            return _tokens.GetAsync(credentials, () =>
                GoogleOAuth.RefreshAsync(http, app, credentials, cancellationToken)
            );
        });
        var paths = new DrivePaths(api, _folders, GoogleAccessTokens.KeyOf(credentials));
        return new GoogleDriveStorage(api, paths, http, rootPath);
    }

    /// <summary>
    /// Asks the token endpoint to refresh a token that doesn't exist: Google answers <c>invalid_grant</c> to a
    /// client it knows (ID and secret right), <c>invalid_client</c> otherwise.
    /// </summary>
    public async Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken)
    {
        if (options.AppValue(GoogleDriveKind, "clientId") is null)
            return new(false, "No client ID: Google Drive is not offered.");
        if (Client(options) is not { } app)
            return new(false, "No client secret: Google Drive is not offered without it.");

        using var http = outbound.CreateClient(Rule);
        try
        {
            await GoogleOAuth.RefreshAsync(http, app, "sfe-test", cancellationToken);
            return new(false, "Google answered something unexpected.");
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.CredentialsEnded)
        {
            return new(true, "Google accepts the client ID and secret.");
        }
        catch (RemoteStorageException error)
        {
            return new(false, error.Message);
        }
    }

    /// <summary>The client ID with its secret (the configuration's, else the one typed); null without both.</summary>
    private GoogleClient? Client(ConnectionOptions options) =>
        options.AppValue(GoogleDriveKind, "clientId") is { } id && secrets.Of(App, options) is { } secret
            ? new GoogleClient(id, secret)
            : null;

    private GoogleClient Configured(ConnectionOptions options) =>
        Client(options)
        ?? throw new RemoteStorageException(RemoteErrorKind.Refused, "Google Drive is not configured on this server.");
}
