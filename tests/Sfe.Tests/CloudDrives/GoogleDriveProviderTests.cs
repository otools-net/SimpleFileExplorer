using System.Security.Cryptography;
using System.Text;
using System.Web;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// <see cref="GoogleDriveProvider"/>'s sign-in, test and access tokens against <see cref="FakeGoogleDrive"/>: what it
/// sends Google, what it keeps, how Google's refusals come out. No test calls Google.
/// </summary>
[TestClass]
public sealed class GoogleDriveProviderTests
{
    private const string Back = "https://sfe.example/app/api/connections/oauth/callback";

    private readonly FakeGoogleDrive _google = new();
    private readonly SettableClock _clock = new();
    private string _secretsFolder = null!;
    private ProviderSecrets _secrets = null!;
    private GoogleDriveProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _secretsFolder = Path.Combine(Path.GetTempPath(), $"sfe-secrets-{Guid.NewGuid():N}");
        _secrets = new ProviderSecrets(_secretsFolder);
        _secrets.Set(GoogleDriveProvider.GoogleDriveKind, FakeGoogleDrive.ClientSecret);
        _provider = new GoogleDriveProvider(new OutboundPolicy(() => _google), _secrets, _clock);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _google.Dispose();
        if (Directory.Exists(_secretsFolder))
            Directory.Delete(_secretsFolder, true);
    }

    [TestMethod]
    public void WithoutAClientIdAndItsSecretGoogleDriveIsNotOffered()
    {
        Assert.IsEmpty(_provider.SignInMethods(new ConnectionOptions()));
        Assert.AreEqual(SignInKind.OAuthRedirect, _provider.SignInMethods(Options()).Single().Kind);

        _secrets.Remove(GoogleDriveProvider.GoogleDriveKind);
        Assert.IsEmpty(_provider.SignInMethods(Options()));
        var configured = Options();
        configured.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientSecret", FakeGoogleDrive.ClientSecret);
        Assert.HasCount(1, _provider.SignInMethods(configured));
        Assert.IsTrue(GoogleDriveProvider.App.SecretRequired);
    }

    [TestMethod]
    public void TheClientIdIsCheckedAsGoogleShowsIt()
    {
        var field = GoogleDriveProvider.App.Fields.Single();

        Assert.AreEqual("connections.google-drive.clientId", GoogleDriveProvider.App.SettingKey(field));
        Assert.IsTrue(field.Accepts("1234567890-a1b2c3d4e5.apps.googleusercontent.com"));
        Assert.IsFalse(field.Accepts("1234567890-a1b2c3d4e5.apps.example.com"));
        Assert.IsFalse(field.Accepts("GOCSPX-secret"));
    }

    [TestMethod]
    public async Task TheSignInSendsTheBrowserToGoogleWithPkceAndKeepsTheVerifier()
    {
        var step = await _provider.BeginSignInAsync(Start(SignInKind.OAuthRedirect), Token);

        var address = new Uri(step.Address!);
        var query = HttpUtility.ParseQueryString(address.Query);
        Assert.AreEqual("accounts.google.com", address.Host);
        Assert.AreEqual(FakeGoogleDrive.ClientId, query["client_id"]);
        Assert.AreEqual(Back, query["redirect_uri"]);
        Assert.AreEqual("code", query["response_type"]);
        Assert.AreEqual(GoogleOAuth.Scope, query["scope"]);
        Assert.AreEqual(("offline", "consent"), (query["access_type"], query["prompt"]));
        Assert.AreEqual("the-state", query["state"]);
        Assert.AreEqual("S256", query["code_challenge_method"]);
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(step.Pending!)));
        Assert.AreEqual(challenge.TrimEnd('=').Replace('+', '-').Replace('/', '_'), query["code_challenge"]);
        Assert.DoesNotContain(step.Pending!, step.Address!);
        Assert.IsEmpty(step.Fields!);
        Assert.IsEmpty(_google.Requests);
    }

    [TestMethod]
    public async Task GoogleShowsNoCodeToCopy()
    {
        var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(SignInKind.OAuthCode), Token)
        );

        Assert.AreEqual(RemoteErrorKind.NotSupported, error.Kind);
    }

    [TestMethod]
    public async Task TheCodeIsTurnedIntoARefreshTokenAndTheAccountNamed()
    {
        var grant = await _provider.CompleteSignInAsync(Completion(FakeGoogleDrive.GoodCode), Token);

        Assert.AreEqual(new ConnectionGrant(FakeGoogleDrive.RefreshToken, "alice@example.org", "perm-alice"), grant);
        var form = HttpUtility.ParseQueryString(_google.Last("/token").Body);
        Assert.AreEqual("authorization_code", form["grant_type"]);
        Assert.AreEqual(("verifier-1", Back), (form["code_verifier"], form["redirect_uri"]));
        Assert.AreEqual(FakeGoogleDrive.ClientSecret, form["client_secret"]);
        Assert.AreEqual("Bearer", _google.Last("/drive/v3/about").Request.Headers.Authorization!.Scheme);
        Assert.IsTrue(_google.Requests.All(r => GoogleDriveProvider.Rule.Allows(r.Request.RequestUri!)));
    }

    [TestMethod]
    public async Task ACodeGoogleRefusesEndsTheSignInWithoutNamingIt()
    {
        var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.CompleteSignInAsync(Completion("wrong-code"), Token)
        );

        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, error.Kind);
        Assert.DoesNotContain("wrong-code", error.Message);
    }

    [TestMethod]
    public async Task TheTestTellsAClientGoogleKnowsFromOneItRefuses()
    {
        Assert.IsFalse((await _provider.TestAsync(new ConnectionOptions(), Token)).Ok);

        var known = await _provider.TestAsync(Options(), Token);
        Assert.IsTrue(known.Ok, known.Message);
        Assert.AreEqual("sfe-test", HttpUtility.ParseQueryString(_google.Last("/token").Body)["refresh_token"]);

        _secrets.Set(GoogleDriveProvider.GoogleDriveKind, "wrong-secret");
        var refused = await _provider.TestAsync(Options(), Token);
        Assert.IsFalse(refused.Ok);
        Assert.DoesNotContain("wrong-secret", refused.Message);

        _secrets.Remove(GoogleDriveProvider.GoogleDriveKind);
        Assert.IsFalse((await _provider.TestAsync(Options(), Token)).Ok);
    }

    [TestMethod]
    public async Task AnAccessTokenServesEveryRequestUntilItEnds()
    {
        await using (var first = _provider.Open(FakeGoogleDrive.RefreshToken, "", Options()))
            await first.SpaceAsync(Token);
        await using (var second = _provider.Open(FakeGoogleDrive.RefreshToken, "", Options()))
            await second.SpaceAsync(Token);
        Assert.AreEqual(1, _google.Refreshes);

        _clock.Now += TimeSpan.FromMinutes(59);
        await using (var later = _provider.Open(FakeGoogleDrive.RefreshToken, "", Options()))
            await later.SpaceAsync(Token);
        Assert.AreEqual(2, _google.Refreshes);
    }

    [TestMethod]
    public async Task AnAccessTokenRefusedIsFetchedAgainOnce()
    {
        await using var storage = _provider.Open(FakeGoogleDrive.RefreshToken, "", Options());
        await storage.SpaceAsync(Token);

        // Google ends access tokens before their time too (a password changed).
        _google.RefreshTokens.Add("other");
        await using (var other = _provider.Open("other", "", Options()))
            await other.SpaceAsync(Token);
        await storage.SpaceAsync(Token);

        Assert.AreEqual(3, _google.Refreshes);
    }

    [TestMethod]
    public async Task ARefusedRefreshEndsTheCredentials()
    {
        _google.RefreshTokens.Clear();
        await using var storage = _provider.Open(FakeGoogleDrive.RefreshToken, "", Options());

        var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.SpaceAsync(Token));

        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, error.Kind);
    }

    private static ConnectionOptions Options()
    {
        var options = new ConnectionOptions();
        options.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientId", FakeGoogleDrive.ClientId);
        return options;
    }

    private static SignInStart Start(SignInKind kind) =>
        new(kind, Options(), Back, "the-state", new Dictionary<string, string>());

    private static SignInCompletion Completion(string code) =>
        new(
            SignInKind.OAuthRedirect,
            Options(),
            "verifier-1",
            Back,
            new Dictionary<string, string> { ["code"] = code }
        );

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
