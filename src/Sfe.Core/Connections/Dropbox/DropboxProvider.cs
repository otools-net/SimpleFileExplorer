using Dropbox.Api;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Connections.Dropbox;

/// <summary>
/// Dropbox, through the app whoever runs the server registered (<see cref="App"/>): signs in with OAuth
/// and PKCE, by the redirect flow when the server's return address is registered at Dropbox, else by the code the
/// person copies. Every call leaves through <see cref="OutboundPolicy"/> with Dropbox's hosts only.
/// </summary>
public sealed class DropboxProvider(OutboundPolicy outbound, ProviderSecrets secrets) : IConnectionProvider
{
    /// <summary>The kind of Dropbox connections, as stored.</summary>
    public const string DropboxKind = "dropbox";

    /// <summary>
    /// The app registered at Dropbox's App Console: its key (public: it is in the address the browser is sent to),
    /// and its secret, optional (PKCE signs in without it). Without an app key, Dropbox is not offered.
    /// </summary>
    public static readonly ProviderApp App = new(
        DropboxKind,
        [
            new(
                "appKey",
                "App key",
                "The key of the app you registered in Dropbox's App Console. Empty: Dropbox isn't offered.",
                "[A-Za-z0-9]{1,64}",
                "An app key is letters and digits, as Dropbox shows it."
            ),
        ],
        "appSecret"
    );

    /// <summary>
    /// What the server calls: the token, the API, the content, the temporary links of ranged reads. The browser
    /// alone goes to the authorize page.
    /// </summary>
    public static readonly OutboundRule Rule = new([
        "api.dropbox.com",
        "api.dropboxapi.com",
        "content.dropboxapi.com",
        "*.dl.dropboxusercontent.com",
    ]);

    /// <summary>What SFE asks of an account: who it is, and its files.</summary>
    public static readonly string[] Scopes =
    [
        "account_info.read",
        "files.metadata.read",
        "files.content.read",
        "files.content.write",
    ];

    /// <inheritdoc/>
    public string Kind => DropboxKind;

    /// <inheritdoc/>
    public string Name => "Dropbox";

    /// <inheritdoc/>
    public string Icon => "globe";

    ProviderApp? IConnectionProvider.App => App;

    /// <inheritdoc/>
    public ProviderCapabilities Capabilities { get; } =
        new()
        {
            RangedReads = true,
            UploadsInParts = true,
            MaxUploadPart = 150L * 1024 * 1024,
            ServerSideCopy = true,
            ServerSideMove = true,
            Thumbnails = true,
            ChangeCursor = true,
            ContentHash = "dropbox",
            OwnTrash = true,
            CaseInsensitiveNames = true,
            FreeSpace = true,
            ReadOnlyItems = true,
        };

    /// <inheritdoc/>
    public IReadOnlyList<SignInMethod> SignInMethods(ConnectionOptions options) =>
        options.AppValue(DropboxKind, "appKey") is null
            ? []
            : [new(SignInKind.OAuthRedirect, []), new(SignInKind.OAuthCode, [])];

    /// <inheritdoc/>
    public Task<SignInStep> BeginSignInAsync(SignInStart start, CancellationToken cancellationToken)
    {
        var key = AppKey(start.Options);
        var redirect = start.Kind switch
        {
            SignInKind.OAuthRedirect => start.ReturnAddress
                ?? throw new RemoteStorageException(RemoteErrorKind.Refused, "No return address."),
            SignInKind.OAuthCode => null,
            _ => throw new RemoteStorageException(RemoteErrorKind.NotSupported, "Dropbox signs in with OAuth."),
        };
        var verifier = DropboxOAuth2Helper.GeneratePKCECodeVerifier();
        var address = DropboxOAuth2Helper.GetAuthorizeUri(
            OAuthResponseType.Code,
            key,
            redirect,
            state: start.State,
            tokenAccessType: TokenAccessType.Offline,
            scopeList: Scopes,
            includeGrantedScopes: IncludeGrantedScopes.None,
            codeChallenge: DropboxOAuth2Helper.GeneratePKCECodeChallenge(verifier)
        );
        IReadOnlyList<SignInField> fields = redirect is null ? [new SignInField("code", "Code shown by Dropbox")] : [];
        return Task.FromResult(new SignInStep(null, address.AbsoluteUri, verifier, fields));
    }

    /// <inheritdoc/>
    public async Task<ConnectionGrant> CompleteSignInAsync(
        SignInCompletion completion,
        CancellationToken cancellationToken
    )
    {
        var code = completion.Fields.GetValueOrDefault("code")?.Trim();
        if (string.IsNullOrEmpty(code) || completion.Pending is null)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "No code from Dropbox.");

        var key = AppKey(completion.Options);
        using var http = outbound.CreateClient(Rule);
        var token = await DropboxErrors.CallAsync(() =>
            DropboxOAuth2Helper.ProcessCodeFlowAsync(
                code,
                key,
                AppSecret(completion.Options),
                completion.Kind == SignInKind.OAuthRedirect ? completion.ReturnAddress : null,
                http,
                completion.Pending
            )
        );
        if (string.IsNullOrEmpty(token.RefreshToken))
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Dropbox gave no lasting sign-in.");

        using var client = new DropboxClient(token.AccessToken, Config(http));
        var account = await DropboxErrors.CallAsync(() => client.Users.GetCurrentAccountAsync());
        return new ConnectionGrant(token.RefreshToken, account.Email, account.AccountId);
    }

    /// <summary>
    /// The files, through a client made from the refresh token (<paramref name="credentials"/>): the SDK fetches
    /// access tokens by itself; a refused refresh is <see cref="RemoteErrorKind.CredentialsEnded"/> at the first call.
    /// </summary>
    public IRemoteStorage Open(string credentials, string rootPath, ConnectionOptions options)
    {
        var http = outbound.CreateClient(Rule);
        var secret = AppSecret(options);
        var config = Config(http);
        var client = secret is null
            ? new DropboxClient(credentials, AppKey(options), config)
            : new DropboxClient(credentials, AppKey(options), secret, config);
        return new DropboxStorage(client, http, rootPath);
    }

    /// <inheritdoc/>
    public async Task<ProviderTest> TestAsync(ConnectionOptions options, CancellationToken cancellationToken)
    {
        if (options.AppValue(DropboxKind, "appKey") is not { } key)
            return new(false, "No app key: Dropbox is not offered.");
        if (AppSecret(options) is not { } secret)
        {
            return new(
                true,
                "An app key is set. Without the app secret it can only be checked by signing in to Dropbox."
            );
        }

        using var http = outbound.CreateClient(Rule);
        using var app = new DropboxAppClient(key, secret, Config(http));
        try
        {
            var echo = await DropboxErrors.CallAsync(() => app.Check.AppAsync("sfe"));
            return echo.Result == "sfe"
                ? new(true, "Dropbox accepts the app key and secret.")
                : new(false, "Dropbox answered something unexpected.");
        }
        catch (RemoteStorageException error)
        {
            return new(
                false,
                error.Kind == RemoteErrorKind.CredentialsEnded
                    ? "Dropbox refused the app key or secret."
                    : error.Message
            );
        }
    }

    /// <summary>The configuration's secret, else the one typed on the setup page; null = PKCE alone.</summary>
    public string? AppSecret(ConnectionOptions options) => secrets.Of(App, options);

    private static string AppKey(ConnectionOptions options) =>
        options.AppValue(DropboxKind, "appKey") is { } key
            ? key
            : throw new RemoteStorageException(RemoteErrorKind.Refused, "Dropbox is not configured on this server.");

    private static DropboxClientConfig Config(HttpClient http) =>
        new("SFE") { HttpClient = http, MaxRetriesOnError = 0 };
}
