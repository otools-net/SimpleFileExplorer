using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Sessions: the cookie (secure, per port, renamed), proxies trusted, sign-in and out, restarts, account and password
/// changes, through HTTP.
/// </summary>
[TestClass]
public sealed class SessionRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task OnlyTrustedProxiesTellTheVisitorsAddressAndScheme()
    {
        var factory = Factory(settings => settings["Sfe:Security:SignInsPerMinute"] = "1");
        await ApiClients.SetUpAsync(factory, Token);

        // Behind a proxy on this computer: each visitor has their own limit, and https at the proxy secures the cookie.
        HttpClient ThroughProxy(string proxy, string visitor)
        {
            var client = ApiClients.CreateFrom(factory, proxy);
            client.DefaultRequestHeaders.Add("X-Forwarded-For", visitor);
            client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
            _disposables.Add(client);
            return client;
        }

        using var first = await SignInAsync(
            ThroughProxy("127.0.0.1", "198.51.100.1"),
            ApiClients.AdminName,
            ApiClients.AdminPassword
        );
        using var second = await SignInAsync(
            ThroughProxy("127.0.0.1", "198.51.100.2"),
            ApiClients.AdminName,
            ApiClients.AdminPassword
        );
        // Not a proxy: what it says about the visitor is ignored.
        var stranger = ThroughProxy("203.0.113.9", "198.51.100.3");
        using var spoofed = await SignInAsync(stranger, ApiClients.AdminName, ApiClients.AdminPassword);
        using var spoofedAgain = await SignInAsync(
            ThroughProxy("203.0.113.9", "198.51.100.4"),
            ApiClients.AdminName,
            ApiClients.AdminPassword
        );

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, second.StatusCode, "Another visitor of the same proxy");
        StringAssert.Contains(
            string.Join(";", first.Headers.GetValues("Set-Cookie")),
            "secure",
            StringComparison.OrdinalIgnoreCase
        );
        Assert.AreEqual(HttpStatusCode.OK, spoofed.StatusCode);
        Assert.DoesNotContain("secure", string.Join(";", spoofed.Headers.GetValues("Set-Cookie")).ToLowerInvariant());
        Assert.AreEqual(
            HttpStatusCode.TooManyRequests,
            spoofedAgain.StatusCode,
            "Its own address counts, whatever it forwards"
        );
    }

    [TestMethod]
    public async Task RequireHttpsSecuresTheCookie()
    {
        var factory = Factory(settings => settings["Sfe:Security:RequireHttps"] = "true");
        (await ApiClients.SetUpAsync(factory, Token)).Dispose();
        var client = Client(factory);

        using var signIn = await SignInAsync(client, ApiClients.AdminName, ApiClients.AdminPassword);

        StringAssert.Contains(
            string.Join(";", signIn.Headers.GetValues("Set-Cookie")),
            "secure",
            StringComparison.OrdinalIgnoreCase
        );
    }

    [TestMethod]
    public async Task SignInAndOutChangeTheSession()
    {
        var factory = Factory();
        await ApiClients.SetUpAsync(factory, Token);
        var client = Client(factory);

        using var anonymous = await client.GetAsync($"{V1}/config", Token);
        using var signIn = await SignInAsync(client, "ADMIN", ApiClients.AdminPassword);
        var session = (await signIn.Content.ReadFromJsonAsync<SessionInfo>(Json, Token))!;
        using var signedIn = await client.GetAsync($"{V1}/config", Token);
        using var signOut = await client.PostAsync($"{V1}/session/logout", null, Token);
        using var after = await client.GetAsync($"{V1}/config", Token);

        Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, signIn.StatusCode, "Names are matched whatever the case");
        Assert.AreEqual(ApiClients.AdminName, session.User?.UserName);
        Assert.IsTrue(session.CanBrowse);
        Assert.AreEqual(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, signOut.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [TestMethod]
    public async Task TheSessionSurvivesARestart()
    {
        string cookie;
        using (var first = Factory())
        {
            var client = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
            using var setup = await client.PostAsJsonAsync(
                $"{V1}/setup",
                new SetupInput(TestLibrary.SetupCode, "admin", "admin-password"),
                Token
            );
            cookie = setup
                .Headers.GetValues("Set-Cookie")
                .Single(c => c.StartsWith(SfeSession.CookieName + "=", StringComparison.Ordinal))
                .Split(';')[0];
        }

        var second = Factory();
        var restarted = second.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        restarted.DefaultRequestHeaders.Add("Cookie", cookie);

        var session = await GetAsync<SessionInfo>(restarted, $"{V1}/session");

        Assert.AreEqual("admin", session.User?.UserName, "The keys are kept on the disk (Sfe:Security:KeysDirectory)");
    }

    [TestMethod]
    public async Task EachPortHasASessionCookieOfItsOwn()
    {
        // Browsers keep cookies per host, not per port: two instances on one host must not share the session's.
        var factory = Factory();
        var client = PortClient(factory, 5000);
        using var setup = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "admin-password"),
            Token
        );
        var cookie = SetCookie(setup, "sfe.session-5000");
        Assert.IsNotNull(cookie, string.Join(" | ", setup.Headers.GetValues("Set-Cookie")));
        Assert.IsNull(SetCookie(setup, SfeSession.CookieName), "Not under the shared name");

        var same = PortClient(factory, 5000);
        same.DefaultRequestHeaders.Add("Cookie", cookie);
        var other = PortClient(factory, 5001);
        other.DefaultRequestHeaders.Add("Cookie", cookie);

        Assert.AreEqual("admin", (await GetAsync<SessionInfo>(same, $"{V1}/session")).User?.UserName);
        Assert.IsNull(
            (await GetAsync<SessionInfo>(other, $"{V1}/session")).User,
            "Another port's cookie isn't this one's"
        );
    }

    [TestMethod]
    public async Task ASessionUnderTheSharedNameIsKeptAndRenamed()
    {
        // A session signed in before the names had ports: read once, then written under this port's name.
        var factory = Factory();
        var client = PortClient(factory, 5000);
        using var setup = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "admin-password"),
            Token
        );
        var value = SetCookie(setup, "sfe.session-5000")!.Split('=', 2)[1];

        var before = PortClient(factory, 5000);
        before.DefaultRequestHeaders.Add("Cookie", $"{SfeSession.CookieName}={value}");
        using var response = await before.GetAsync($"{V1}/session", Token);
        var session = (await response.Content.ReadFromJsonAsync<SessionInfo>(Json, Token))!;

        Assert.AreEqual("admin", session.User?.UserName);
        Assert.IsNotNull(SetCookie(response, "sfe.session-5000"), "Written under the new name");
        var removed = response
            .Headers.GetValues("Set-Cookie")
            .SingleOrDefault(c => c.StartsWith(SfeSession.CookieName + "=;", StringComparison.Ordinal));
        Assert.IsNotNull(removed, "The shared one is removed");
        StringAssert.Contains(removed, "expires=Thu, 01 Jan 1970");

        // One this instance can't read (another instance's) is left alone.
        var foreign = PortClient(factory, 5000);
        foreign.DefaultRequestHeaders.Add("Cookie", $"{SfeSession.CookieName}=another-instances-session");
        using var left = await foreign.GetAsync($"{V1}/session", Token);
        Assert.IsNull((await left.Content.ReadFromJsonAsync<SessionInfo>(Json, Token))!.User);
        Assert.IsFalse(
            left.Headers.TryGetValues("Set-Cookie", out var set)
                && set.Any(c => c.StartsWith(SfeSession.CookieName + "=", StringComparison.Ordinal))
        );
    }

    private static HttpClient PortClient(WebApplicationFactory<Program> factory, int port)
    {
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri($"http://localhost:{port}"),
                HandleCookies = false,
            }
        );
        client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
        return client;
    }

    /// <summary>The <c>name=value</c> of the cookie <paramref name="name"/> a response sets, if it sets it.</summary>
    private static string? SetCookie(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies
                .FirstOrDefault(c =>
                    c.StartsWith(name + "=", StringComparison.Ordinal)
                    && !c.StartsWith(name + "=;", StringComparison.Ordinal)
                )
                ?.Split(';')[0]
            : null;

    [TestMethod]
    public async Task ChangingAnAccountEndsItsSessions()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);
        var users = await GroupAsync(admin, BuiltInGroup.Users);
        var alice = await CreateUserAsync(
            admin,
            new UserInput("alice", Password: "alice-password", GroupIds: [users.Id])
        );
        var aliceClient = await ApiClients.SignInAsync(factory, "alice", "alice-password", Token);

        using var before = await aliceClient.GetAsync($"{V1}/config", Token);
        using (
            var disabled = await admin.PutAsJsonAsync(
                $"{V1}/access/users/{alice.Id}",
                new UserInput("alice", Disabled: true, GroupIds: [users.Id]),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, disabled.StatusCode);
        }

        using var after = await aliceClient.GetAsync($"{V1}/config", Token);
        using var signIn = await SignInAsync(Client(factory), "alice", "alice-password");

        Assert.AreEqual(HttpStatusCode.OK, before.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, after.StatusCode);
        StringAssert.Contains(await signIn.Content.ReadAsStringAsync(Token), "disabled");
    }

    [TestMethod]
    public async Task OwnPasswordChangesKeepTheSession()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Token);

        using var wrong = await admin.PutAsJsonAsync(
            $"{V1}/session/password",
            new PasswordChange("not-it", "new-password-1"),
            Token
        );
        using var changed = await admin.PutAsJsonAsync(
            $"{V1}/session/password",
            new PasswordChange(ApiClients.AdminPassword, "new-password-1"),
            Token
        );
        using var still = await admin.GetAsync($"{V1}/config", Token);
        using var old = await SignInAsync(Client(factory), ApiClients.AdminName, ApiClients.AdminPassword);
        using var fresh = await SignInAsync(Client(factory), ApiClients.AdminName, "new-password-1");

        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, still.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, old.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, fresh.StatusCode);
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }

    private HttpClient Client(WebApplicationFactory<Program> factory)
    {
        var client = ApiClients.Create(factory);
        _disposables.Add(client);
        return client;
    }

    private Task<HttpResponseMessage> SignInAsync(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync($"{V1}/session/login", new SignInRequest(userName, password), Token);

    private async Task<GroupInfo> GroupAsync(HttpClient admin, BuiltInGroup builtIn) =>
        (await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups")).Single(g => g.BuiltIn == builtIn);

    private async Task<UserInfo> CreateUserAsync(HttpClient admin, UserInput input)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/access/users", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(Json, Token))!;
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
