using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.PasskeyCalls;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Passkeys through the routes (agents/docs/features/passkeys.md), with a software authenticator: one added on My
/// account signs in without a password; the checks of WebAuthn refuse another site, another origin, a challenge used
/// twice, late or from another browser, a counter going back, an authenticator that didn't verify its user; a removed
/// passkey and a disabled account sign nobody in.
/// </summary>
[TestClass]
public sealed class PasskeyRouteTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:PublicAddress"] = Origin;
            settings["Sfe:Security:MaxFailedSignIns"] = "3";
            // A passkey sign-in takes two requests under the limit; these tests make many from one address.
            settings["Sfe:Security:SignInsPerMinute"] = "200";
        });
        _admin = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _admin.Dispose();
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    [DataRow(false, DisplayName = "ES256")]
    [DataRow(true, DisplayName = "RS256")]
    public async Task APasskeyAddedOnMyAccountSignsInWithoutAPassword(bool rsa)
    {
        var (sam, account) = await SamAsync();
        var before = await SessionAsync(Browser());
        var key = Keep(Authenticator(rsa));
        await AddOkAsync(account, key, "sam-password", Token);
        var browser = Browser();
        var offered = await SessionAsync(browser);

        var (status, body, text) = await SignInWithAsync(browser, key, Token);
        var listed = await account.GetFromJsonAsync<JsonObject>($"{V1}/me/passkeys", Token);

        Assert.IsFalse(before["passkeys"]!.GetValue<bool>(), "No passkey anywhere: the sign-in page offers none");
        Assert.IsTrue(offered["passkeys"]!.GetValue<bool>());
        Assert.AreEqual(HttpStatusCode.OK, status, text);
        Assert.AreEqual(sam.Id, body!["user"]!["id"]!.GetValue<int>());
        Assert.AreEqual(HttpStatusCode.OK, await ConfigStatusAsync(browser));
        var passkey = listed!["passkeys"]!.AsArray().Single()!;
        Assert.AreEqual("Phone", passkey["name"]!.GetValue<string>());
        Assert.IsNotNull(passkey["lastUsed"]?.GetValue<DateTime>(), "Its last use is kept");
    }

    [TestMethod]
    public async Task AddingAPasskeyNeedsThePassword()
    {
        var (_, account) = await SamAsync();

        var (status, _, body) = await AddOptionsAsync(account, "not-it", Token);
        using var visitor = await Browser().PostAsJsonAsync($"{V1}/me/passkeys/options", new { password = "x" }, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, status);
        StringAssert.Contains(body, "not the current password");
        Assert.AreEqual(HttpStatusCode.Unauthorized, visitor.StatusCode);
    }

    [TestMethod]
    [DataRow("https://evil.example", RpId, DisplayName = "another origin")]
    [DataRow(Origin, "evil.example", DisplayName = "another site")]
    [DataRow("http://files.example.com", RpId, DisplayName = "http")]
    public async Task AnAnswerForAnotherSiteIsRefused(string origin, string rpId)
    {
        var (_, account) = await SamAsync();
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        var stranger = Keep(new SoftAuthenticator(origin, rpId));
        var (_, options, _) = await AddOptionsAsync(account, "sam-password", Token);

        var (added, _, _) = await AddAsync(account, stranger, options!, Token);
        key.Origin = origin;
        key.RpId = rpId;
        var (signedIn, _, text) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, added, "Made for another site");
        Assert.AreEqual(HttpStatusCode.BadRequest, signedIn, text);
    }

    [TestMethod]
    public async Task AChallengeWorksOnceInTimeAndInItsBrowser()
    {
        var clock = new SettableClock();
        var factory = Keep(
            _factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton(new PendingPasskeys(clock))))
        );
        var (_, account) = await SamAsync(factory);
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        var browser = Browser(factory);
        var options = await SignInOptionsAsync(browser, Token);
        var answer = key.Get(options);

        var (first, _, _) = await SignInAsync(browser, answer, Token);
        var (again, _, againText) = await SignInAsync(Browser(factory), answer, Token);
        var other = Browser(factory);
        var (stolen, _, _) = await SignInAsync(other, key.Get(await SignInOptionsAsync(browser, Token)), Token);
        var late = key.Get(await SignInOptionsAsync(browser, Token));
        clock.Now += PendingPasskeys.Lifetime + TimeSpan.FromSeconds(1);
        var (expired, _, _) = await SignInAsync(browser, late, Token);

        Assert.AreEqual(HttpStatusCode.OK, first);
        Assert.AreEqual(HttpStatusCode.BadRequest, again);
        StringAssert.Contains(againText, "expired");
        Assert.AreEqual(HttpStatusCode.BadRequest, stolen, "Asked in one browser, answered in another");
        Assert.AreEqual(HttpStatusCode.BadRequest, expired, "After 5 minutes");
    }

    [TestMethod]
    public async Task ACounterGoingBackIsRefusedAndZeroIsTaken()
    {
        var (_, account) = await SamAsync();
        var counting = Keep(Authenticator());
        counting.Counter = 5;
        counting.CounterStep = 1;
        await AddOkAsync(account, counting, "sam-password", Token);
        var synced = Keep(Authenticator());
        await AddOkAsync(account, synced, "sam-password", Token);

        var (up, _, _) = await SignInWithAsync(Browser(), counting, Token);
        counting.Counter = 3;
        var (back, _, _) = await SignInWithAsync(Browser(), counting, Token);
        counting.Counter = 0;
        counting.CounterStep = 0;
        var (zero, _, _) = await SignInWithAsync(Browser(), counting, Token);
        var (always, _, _) = await SignInWithAsync(Browser(), synced, Token);
        var (stillZero, _, _) = await SignInWithAsync(Browser(), synced, Token);

        Assert.AreEqual(HttpStatusCode.OK, up);
        Assert.AreEqual(HttpStatusCode.BadRequest, back, "A copied authenticator, maybe");
        Assert.AreEqual(HttpStatusCode.OK, zero, "Back to 0 is taken (logged)");
        Assert.AreEqual(HttpStatusCode.OK, always);
        Assert.AreEqual(HttpStatusCode.OK, stillZero);
    }

    [TestMethod]
    public async Task WithoutUserVerificationNothingIsAddedNorSignedIn()
    {
        var (_, account) = await SamAsync();
        var lax = Keep(Authenticator());
        lax.UserVerified = false;
        var (_, options, _) = await AddOptionsAsync(account, "sam-password", Token);
        var (refused, _, _) = await AddAsync(account, lax, options!, Token);
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        key.UserVerified = false;

        var (signedIn, _, _) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, refused);
        Assert.AreEqual(HttpStatusCode.BadRequest, signedIn, "A passkey without a password must verify its user");
    }

    [TestMethod]
    public async Task TheAnswerOfAnotherCeremonyIsRefused()
    {
        var (_, account) = await SamAsync();
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        key.TypeOverride = "webauthn.create";

        var (status, _, _) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, status);
    }

    [TestMethod]
    public async Task ARemovedPasskeySignsNobodyInAndRemovingNeedsThePassword()
    {
        var (_, account) = await SamAsync();
        var key = Keep(Authenticator());
        var id = await AddOkAsync(account, key, "sam-password", Token);

        using var renamed = await account.PutAsJsonAsync($"{V1}/me/passkeys/{id}", new { name = "Laptop" }, Token);
        var name = (await account.GetFromJsonAsync<JsonObject>($"{V1}/me/passkeys", Token))!["passkeys"]![0]!["name"];
        using var wrong = await RemoveAsync(account, id, "not-it");
        using var removed = await RemoveAsync(account, id, "sam-password");
        var (status, _, _) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.AreEqual("Laptop", name!.GetValue<string>());
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, status);
    }

    [TestMethod]
    public async Task ADisabledAccountsPasskeySignsNobodyIn()
    {
        var (sam, account) = await SamAsync();
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        using (
            await _admin.PutAsJsonAsync(
                $"{V1}/access/users/{sam.Id}",
                new UserInput("sam", Disabled: true, GroupIds: [.. sam.Groups.Select(g => g.GroupId)]),
                Json,
                Token
            )
        ) { }

        var (status, _, text) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, status);
        StringAssert.Contains(text, "disabled");
    }

    [TestMethod]
    public async Task WrongAnswersWaitLikeWrongPasswords()
    {
        var (_, account) = await SamAsync();
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        var stranger = Keep(Authenticator());
        stranger.UserHandle = key.UserHandle;
        var browser = Browser();

        var texts = new List<string>();
        for (var i = 0; i < 3; i++)
            texts.Add((await SignInWithAsync(browser, stranger, Token)).Text);
        var (blocked, _, _) = await SignInWithAsync(browser, key, Token);

        StringAssert.Contains(texts[0], "could not sign you in");
        StringAssert.Contains(texts[2], "Too many");
        Assert.AreEqual(HttpStatusCode.BadRequest, blocked, "That address waits, whatever the passkey");
    }

    [TestMethod]
    public async Task WithoutAPublicAddressOnlyTheServersOwnComputerUsesPasskeys()
    {
        var factory = Keep(_factory.WithWebHostBuilder(b => b.UseSetting("Sfe:PublicAddress", "")));
        var away = Browser(factory, "198.51.100.30");
        var here = Browser(factory, "127.0.0.1");

        using var refused = await away.PostAsync($"{V1}/session/passkey/options", null, Token);
        var options = await SignInOptionsAsync(here, Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Token), "localhost");
        Assert.AreEqual("localhost", options["rpId"]!.GetValue<string>());
        Assert.AreEqual("required", options["userVerification"]!.GetValue<string>());
    }

    private Task<HttpResponseMessage> RemoveAsync(HttpClient account, int id, string password) =>
        account.SendAsync(
            new HttpRequestMessage(HttpMethod.Delete, $"{V1}/me/passkeys/{id}")
            {
                Content = JsonContent.Create(new { password }),
            },
            Token
        );

    /// <summary>Sam, of the Users group, and a browser signed in as Sam.</summary>
    private async Task<(UserInfo Sam, HttpClient Account)> SamAsync(WebApplicationFactory<Program>? factory = null)
    {
        var sam = await CreateUserAsync(
            _admin,
            "sam",
            [(await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id],
            Token
        );
        var account = await ApiClients.SignInAsync(factory ?? _factory, "sam", "sam-password", Token);
        _disposables.Add(account);
        return (sam, account);
    }

    private HttpClient Browser(WebApplicationFactory<Program>? factory = null, string address = "198.51.100.30")
    {
        var client = ApiClients.CreateFrom(factory ?? _factory, address);
        _disposables.Add(client);
        return client;
    }

    private T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }

    private async Task<JsonObject> SessionAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<JsonObject>($"{V1}/session", Token))!;

    private async Task<HttpStatusCode> ConfigStatusAsync(HttpClient browser)
    {
        using var answer = await browser.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
