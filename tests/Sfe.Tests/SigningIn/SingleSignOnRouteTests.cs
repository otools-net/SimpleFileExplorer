using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Signing in with the single sign-on provider (agents/docs/features/single-sign-on-security.md) against
/// <see cref="FakeOidcProvider"/>: the whole flow, the checks of the provider's answer, the browser binding, the
/// return path, and the local administrator's password beside it.
/// </summary>
[TestClass]
public sealed class SingleSignOnRouteTests
{
    private TestLibrary _library = null!;
    private readonly FakeOidcProvider _provider = new();
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task APersonSignsInGetsAnAccountAndComesBackToThePageAsked()
    {
        var factory = await ReadyFactoryAsync();
        var browser = Browser(factory);

        var authorization = await browser.StartAsync("?return=/browse/Media&remember=true", Cancel);
        var code = _provider.Authorize(authorization, Ann());
        var landed = await browser.CallbackAsync(
            $"?code={code}&state={SingleSignOnBrowser.StateOf(authorization)}",
            Cancel
        );
        var session = await SessionAsync(browser.Client);

        Assert.AreEqual(FakeOidcProvider.Issuer + "/authorize", authorization.GetLeftPart(UriPartial.Path));
        StringAssert.Contains(authorization.Query, Uri.EscapeDataString("openid profile email"));
        Assert.AreEqual("/browse/Media", landed);
        Assert.AreEqual(
            ("ann", "Ann Example", false),
            (session.User!.UserName, session.User.DisplayName, session.User.Local)
        );
        var request = _provider.TokenRequests.Single();
        Assert.AreEqual(43, request["code_verifier"].Length);
        Assert.AreEqual(SingleSignOnBrowser.PublicAddress + "/api/session/sso/callback", request["redirect_uri"]);
        StringAssert.StartsWith(request["authorization"], "Basic ");
        Assert.IsFalse(request.ContainsKey("client_secret"));

        await using var db = await Db(factory);
        var user = await db.Users.SingleAsync(u => u.UserName == "ann", Cancel);
        var login = await db.ExternalLogins.SingleAsync(Cancel);
        Assert.AreEqual((ExternalLogin.OpenIdSource, null), (user.Source, user.PasswordHash));
        Assert.AreEqual((user.Id, FakeOidcProvider.Issuer, "ann-subject"), (login.UserId, login.Issuer, login.Subject));
        Assert.AreEqual("ann@example.com", user.Email);
        Assert.IsNotNull(user.EmailConfirmed);
    }

    [TestMethod]
    public async Task TheSecondSignInFindsTheSameAccountAndTheMappedGroupsFollowTheClaim()
    {
        var factory = await ReadyFactoryAsync();
        int users;
        int family;
        await using (var db = await Db(factory))
        {
            users = (await db.Groups.SingleAsync(g => g.BuiltIn == BuiltInGroup.Users, Cancel)).Id;
            var group = await db.Groups.SingleAsync(g => g.BuiltIn == BuiltInGroup.Guests, Cancel);
            group.ExternalName = "family";
            family = group.Id;
            await db.SaveChangesAsync(Cancel);
        }
        Changed(factory);

        await Browser(factory).SignInAsync(_provider, Ann() with { Groups = ["family", "unmapped"] }, Cancel);
        var first = await GroupsOfAsync(factory, "ann");
        await using (var db = await Db(factory))
        {
            // A membership added by hand is the administrators': the provider never removes it.
            var ann = await db.Users.SingleAsync(u => u.UserName == "ann", Cancel);
            db.GroupMembers.Add(new GroupMember { UserId = ann.Id, GroupId = users });
            await db.SaveChangesAsync(Cancel);
        }
        Changed(factory);
        await Browser(factory).SignInAsync(_provider, Ann() with { Groups = [] }, Cancel);
        var second = await GroupsOfAsync(factory, "ann");

        CollectionAssert.AreEquivalent(new[] { family }, first);
        CollectionAssert.AreEquivalent(new[] { users }, second);
        await using var check = await Db(factory);
        Assert.AreEqual(1, await check.Users.CountAsync(u => u.Source == ExternalLogin.OpenIdSource, Cancel));
    }

    [TestMethod]
    public async Task ATokenFailingAnyCheckSignsNobodyIn()
    {
        var factory = await ReadyFactoryAsync();
        TokenTweaks[] wrong =
        [
            new(Issuer: "https://other.test"),
            new(Audience: "another-client"),
            new(Nonce: "another-nonce"),
            new(Key: _provider.ForeignKey),
            new(Unsigned: true),
            new(Shift: TimeSpan.FromHours(-1)),
            new(Shift: TimeSpan.FromHours(1)),
        ];

        foreach (var (tweaks, index) in wrong.Select((t, i) => (t, i)))
        {
            // One address each: the sign-in rate limit counts starts and callbacks.
            var browser = Browser(factory, $"203.0.113.{index + 10}");
            var landed = await browser.SignInAsync(_provider, Ann(), Cancel, tweaks);

            Assert.AreEqual("/login?sso=refused", landed, tweaks.ToString());
            Assert.IsNull((await SessionAsync(browser.Client)).User, tweaks.ToString());
        }
        await using var db = await Db(factory);
        Assert.AreEqual(0, await db.ExternalLogins.CountAsync(Cancel));
    }

    [TestMethod]
    public async Task OnlyTheBrowserThatStartedEndsTheSignInAndOnlyOnce()
    {
        var factory = await ReadyFactoryAsync();
        var victim = Browser(factory);
        var attacker = Browser(factory);

        // The attacker's own sign-in, its callback opened in the victim's browser: refused (login CSRF).
        var authorization = await attacker.StartAsync("?return=/browse", Cancel);
        var code = _provider.Authorize(authorization, Ann());
        var query = $"?code={code}&state={SingleSignOnBrowser.StateOf(authorization)}";
        var forced = await victim.CallbackAsync(query, Cancel);
        var late = await attacker.CallbackAsync(query, Cancel);
        var unknown = await victim.CallbackAsync("?code=x&state=never-given", Cancel);

        Assert.AreEqual("/login?sso=expired", forced);
        Assert.AreEqual("/login?sso=expired", late, "the state was spent by the first callback");
        Assert.AreEqual("/login?sso=expired", unknown);
        Assert.IsNull((await SessionAsync(victim.Client)).User);
        Assert.IsNull((await SessionAsync(attacker.Client)).User);
    }

    [TestMethod]
    public async Task TheProvidersRefusalAndForeignReturnPathsSendNowhereElse()
    {
        var factory = await ReadyFactoryAsync();
        var browser = Browser(factory);

        var authorization = await browser.StartAsync("?return=/browse", Cancel);
        var denied = await browser.CallbackAsync(
            $"?error=access_denied&error_description=No&state={SingleSignOnBrowser.StateOf(authorization)}",
            Cancel
        );
        string[] landed =
        [
            await Browser(factory).SignInAsync(_provider, Ann(), Cancel, start: "?return=//evil.example/x"),
            await Browser(factory).SignInAsync(_provider, Ann(), Cancel, start: "?return=https://evil.example/"),
            await Browser(factory).SignInAsync(_provider, Ann(), Cancel, start: "?return=/%5Cevil.example"),
        ];

        Assert.AreEqual("/login?sso=refused", denied);
        CollectionAssert.AreEqual(new[] { "/", "/", "/" }, landed);
    }

    [TestMethod]
    public async Task ABrowserOnAnotherAddressIsSentToThePublicAddressOnce()
    {
        await using var factory = SingleSignOnBrowser.Factory(_library, _provider, settings =>
            settings["Sfe:PublicAddress"] = "https://files.example.com/sfe/"
        );
        (await ApiClients.SetUpAsync(factory, Cancel)).Dispose();
        var browser = Browser(factory);

        using var first = await browser.Client.GetAsync($"{V1}/session/sso/start?return=/browse", Cancel);
        var again = await browser.StartAsync("?return=/browse&hop=1", Cancel);

        Assert.AreEqual(
            "https://files.example.com/sfe/api/v1/session/sso/start?return=%2Fbrowse&remember=false&hop=1",
            first.Headers.Location!.OriginalString
        );
        StringAssert.Contains(
            again.Query,
            "redirect_uri=" + Uri.EscapeDataString("https://files.example.com/sfe/api/session/sso/callback")
        );
    }

    [TestMethod]
    public async Task WithoutAccountCreationAnUnknownPersonIsRefused()
    {
        var factory = await ReadyFactoryAsync(settings => settings["Sfe:SingleSignOn:CreateAccounts"] = "false");

        var landed = await Browser(factory).SignInAsync(_provider, Ann(), Cancel);

        Assert.AreEqual("/login?sso=no-account", landed);
        await using var db = await Db(factory);
        Assert.IsFalse(await db.Users.AnyAsync(u => u.UserName == "ann", Cancel));
    }

    [TestMethod]
    public async Task ADisabledAccountIsRefusedAndItsTakenNameGetsASuffix()
    {
        var factory = await ReadyFactoryAsync();
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        _disposables.Add(admin);
        using (
            var made = await admin.PostAsJsonAsync(
                $"{V1}/access/users",
                new UserInput("ann", Password: "a-long-password-1"),
                TokenClients.Json,
                Cancel
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Created, made.StatusCode, await made.Content.ReadAsStringAsync(Cancel));
        }

        await Browser(factory).SignInAsync(_provider, Ann(), Cancel);
        await using (var db = await Db(factory))
        {
            var created = await db.Users.SingleAsync(u => u.Source == ExternalLogin.OpenIdSource, Cancel);
            Assert.AreEqual("ann-2", created.UserName);
            created.Disabled = true;
            await db.SaveChangesAsync(Cancel);
        }
        Changed(factory);
        var browser = Browser(factory);
        var landed = await browser.SignInAsync(_provider, Ann(), Cancel);

        Assert.AreEqual("/login?sso=disabled", landed);
        Assert.IsNull((await SessionAsync(browser.Client)).User);
    }

    [TestMethod]
    public async Task TheLocalAdministratorStillSignsInWithThePasswordAndThePageOffersTheButton()
    {
        var factory = await ReadyFactoryAsync();
        var visitor = ApiClients.Create(factory);
        _disposables.Add(visitor);

        var offered = await SessionAsync(visitor);
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        _disposables.Add(admin);
        var signedIn = await SessionAsync(admin);

        Assert.AreEqual("Fake ID", offered.SingleSignOn);
        Assert.AreEqual(
            (ApiClients.AdminName, true, true),
            (signedIn.User!.UserName, signedIn.User.IsServerAdmin, signedIn.User.Local)
        );
    }

    [TestMethod]
    public async Task SingleSignOnOffOrIncompleteIsNeitherOfferedNorStarted()
    {
        var factory = await ReadyFactoryAsync(settings => settings["Sfe:PublicAddress"] = "");
        var browser = Browser(factory);

        var session = await SessionAsync(browser.Client);
        using var start = await browser.Client.GetAsync($"{V1}/session/sso/start", Cancel);

        Assert.IsNull(session.SingleSignOn);
        Assert.AreEqual("/login?sso=failed", start.Headers.Location!.OriginalString);
        Assert.IsEmpty(_provider.TokenRequests);
    }

    private async Task<WebApplicationFactory<Program>> ReadyFactoryAsync(
        Action<IDictionary<string, string?>>? configure = null
    )
    {
        var factory = SingleSignOnBrowser.Factory(_library, _provider, configure);
        _disposables.Add(factory);
        (await ApiClients.SetUpAsync(factory, Cancel)).Dispose();
        return factory;
    }

    private SingleSignOnBrowser Browser(WebApplicationFactory<Program> factory, string? address = null)
    {
        var browser = new SingleSignOnBrowser(factory, address);
        _disposables.Add(browser);
        return browser;
    }

    private static FakePerson Ann() =>
        new("ann-subject", "ann@example.com", EmailVerified: true, UserName: "ann", Name: "Ann Example");

    private async Task<SessionInfo> SessionAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<SessionInfo>($"{V1}/session", TokenClients.Json, Cancel))!;

    private async Task<int[]> GroupsOfAsync(WebApplicationFactory<Program> factory, string name)
    {
        await using var db = await Db(factory);
        var user = await db.Users.Include(u => u.Groups).SingleAsync(u => u.UserName == name, Cancel);
        return user.Groups.Select(m => m.GroupId).ToArray();
    }

    private Task<AccessDbContext> Db(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>().CreateDbContextAsync(Cancel);

    private static void Changed(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<AccessChanges>().Changed();
}
