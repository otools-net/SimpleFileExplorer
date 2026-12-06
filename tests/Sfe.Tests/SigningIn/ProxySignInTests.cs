using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Signing in by a trusted proxy's header (agents/docs/features/proxy-sign-in.md): believed only from the connection's
/// own address named in <c>TrustedProxies</c> (never from <c>X-Forwarded-For</c>), off by default; the session follows
/// the person the proxy names; disabled accounts and server administrators are refused; groups follow the header.
/// </summary>
[TestClass]
public sealed class ProxySignInTests
{
    /// <summary>The proxy's address (TEST-NET-1), named in <c>TrustedProxies</c>.</summary>
    private const string Proxy = "192.0.2.10";

    /// <summary>Another computer of the network, not trusted.</summary>
    private const string Stranger = "192.0.2.66";

    private TestLibrary _library = null!;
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
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task OffByDefaultTheHeaderSignsNobodyIn()
    {
        var factory = await FactoryAsync(enabled: false);
        await CreateUserAsync(factory, "bob");

        var session = await SessionAsync(Browser(factory, Proxy), "bob");

        Assert.IsNull(session.User);
    }

    [TestMethod]
    public async Task ATrustedProxysHeaderSignsTheAccountOfThatNameInWithoutSfesSecondStep()
    {
        await using (var before = await FactoryAsync())
            await CreateUserAsync(before, "bob");
        // The same server once a second step is required of everyone with a local account.
        var factory = ApiClients.CreateFactory(_library, settings =>
        {
            Trust(settings);
            settings["Sfe:Security:RequireSecondStep"] = "Everyone";
        });
        _disposables.Add(factory);
        var browser = Browser(factory, Proxy);

        var session = await SessionAsync(browser, "BOB");
        using var browse = await SendAsync(browser, $"{V1}/me/sessions", "BOB");

        Assert.AreEqual("bob", session.User?.UserName, "names ignore case");
        Assert.AreEqual(HttpStatusCode.OK, browse.StatusCode, "the proxy asked for its own second step");
        await using var db = await Db(factory);
        var link = await db.ExternalLogins.SingleAsync(Cancel);
        Assert.AreEqual((ExternalLogin.ProxySource, "bob"), (link.Source, link.Subject));
    }

    [TestMethod]
    public async Task TheHeaderFromAnotherAddressIsIgnoredEvenWithAForwardedForNamingTheProxy()
    {
        var factory = await FactoryAsync();
        await CreateUserAsync(factory, "bob");
        var stranger = Browser(factory, Stranger);
        var spoofing = Browser(factory, Stranger);
        spoofing.DefaultRequestHeaders.Add("X-Forwarded-For", Proxy);

        var direct = await SessionAsync(stranger, "bob");
        var forwarded = await SessionAsync(spoofing, "bob");

        Assert.IsNull(direct.User);
        Assert.IsNull(forwarded.User);
    }

    [TestMethod]
    public async Task TheSessionFollowsThePersonTheProxyNamesAndCountsOnlyWhileItNamesThem()
    {
        var factory = await FactoryAsync();
        await CreateUserAsync(factory, "bob");
        await CreateUserAsync(factory, "carol");
        var browser = Browser(factory, Proxy);

        var bob = await SessionAsync(browser, "bob");
        var carol = await SessionAsync(browser, "carol");
        var nobody = await SessionAsync(browser, null);
        var carolAgain = await SessionAsync(browser, "carol");

        Assert.AreEqual("bob", bob.User?.UserName);
        Assert.AreEqual("carol", carol.User?.UserName, "another person signed in to the proxy");
        Assert.IsNull(nobody.User, "a proxy's session counts only with its person named");
        Assert.AreEqual("carol", carolAgain.User?.UserName);
        await using var db = await Db(factory);
        var bobId = bob.User!.Id;
        Assert.AreEqual(0, await db.Sessions.CountAsync(s => s.UserId == bobId, Cancel), "bob's session ended");
        Assert.AreEqual(1, await db.Sessions.CountAsync(s => s.UserId == carol.User!.Id, Cancel), "one session");
    }

    [TestMethod]
    public async Task AClientWithoutCookiesGoesOnWithOneSession()
    {
        var factory = await FactoryAsync();
        var bob = await CreateUserAsync(factory, "bob");
        using var noCookies = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        noCookies.DefaultRequestHeaders.Add(ApiClients.AddressHeader, Proxy);

        for (var i = 0; i < 3; i++)
            Assert.AreEqual("bob", (await SessionAsync(noCookies, "bob")).User?.UserName);

        await using var db = await Db(factory);
        Assert.AreEqual(1, await db.Sessions.CountAsync(s => s.UserId == bob.Id, Cancel));
    }

    [TestMethod]
    public async Task ADisabledAccountIsRefusedAndItsSessionEnds()
    {
        var factory = await FactoryAsync();
        var bob = await CreateUserAsync(factory, "bob");
        var browser = Browser(factory, Proxy);
        var before = await SessionAsync(browser, "bob");

        await UpdateUserAsync(factory, bob.Id, new UserInput("bob", Disabled: true));
        var after = await SessionAsync(browser, "bob");
        var fresh = await SessionAsync(Browser(factory, Proxy), "bob");

        Assert.AreEqual("bob", before.User?.UserName);
        Assert.IsNull(after.User);
        Assert.IsNull(fresh.User);
    }

    [TestMethod]
    public async Task AServerAdministratorIsNeverSignedInByTheHeaderAndAPasswordSessionStays()
    {
        var factory = await FactoryAsync(settings => settings["Sfe:ProxySignIn:CreateAccounts"] = "true");
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        _disposables.Add(admin);
        admin.DefaultRequestHeaders.Add(ApiClients.AddressHeader, Proxy);

        var byHeader = await SessionAsync(Browser(factory, Proxy), ApiClients.AdminName);
        var password = await SessionAsync(admin, "bob");

        Assert.IsNull(byHeader.User);
        Assert.AreEqual(ApiClients.AdminName, password.User?.UserName, "a password session stays");
        await using var db = await Db(factory);
        Assert.IsFalse(await db.ExternalLogins.AnyAsync(Cancel));
        Assert.IsFalse(await db.Users.AnyAsync(u => u.UserName == "bob", Cancel), "nothing made for bob there");
    }

    [TestMethod]
    public async Task AccountsAreMadeOnlyWhenAllowedNeverServerAdministratorsAndGroupsFollowTheHeader()
    {
        var factory = await FactoryAsync(settings =>
        {
            settings["Sfe:ProxySignIn:CreateAccounts"] = "true";
            settings["Sfe:ProxySignIn:GroupsHeader"] = "Remote-Groups";
            settings["Sfe:ProxySignIn:EmailHeader"] = "Remote-Email";
        });
        var admin = await AdminAsync(factory);
        var family = await CreateGroupAsync(admin, new GroupInput("Family", "family", [Rights.Browse]));
        var browser = Browser(factory, Proxy);

        var first = await SessionAsync(browser, "dana", "family,admins", "dana@example.com");
        // Another browser (the proxy names its visitor): its sign-in reads the account again.
        var other = Browser(factory, Proxy);
        other.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");
        var second = await SessionAsync(other, "dana", "admins");

        Assert.AreEqual("dana", first.User?.UserName);
        Assert.IsFalse(first.User!.IsServerAdmin);
        Assert.IsFalse(first.User.Local);
        Assert.AreEqual("dana", second.User?.UserName);
        await using var db = await Db(factory);
        var dana = await db.Users.Include(u => u.Groups).SingleAsync(u => u.UserName == "dana", Cancel);
        Assert.AreEqual(ExternalLogin.ProxySource, dana.Source);
        Assert.AreEqual("dana@example.com", dana.Email);
        Assert.IsFalse(dana.IsServerAdmin);
        Assert.IsFalse(dana.Groups.Any(m => m.GroupId == family.Id), "the second visit's groups left Family");
    }

    [TestMethod]
    public async Task WithoutCreatingTheAccountMustExist()
    {
        var factory = await FactoryAsync();

        var session = await SessionAsync(Browser(factory, Proxy), "nobody");

        Assert.IsNull(session.User);
        await using var db = await Db(factory);
        Assert.IsFalse(await db.Users.AnyAsync(u => u.UserName == "nobody", Cancel));
    }

    [TestMethod]
    public async Task AccessTokensIgnoreTheHeaderAndSigningOutGivesTheProxysSignOutPage()
    {
        var factory = await FactoryAsync(settings =>
            settings["Sfe:ProxySignIn:SignOutAddress"] = "https://auth.example.com/logout"
        );
        var bob = await CreateUserAsync(factory, "bob");
        var token = await TokenClients.CreateAsync(factory, bob.Id, new AccessTokenDraft("t"), Cancel);
        using var bearer = TokenClients.Bearer(factory, token.Secret, Proxy);
        var browser = Browser(factory, Proxy);
        await SessionAsync(browser, "bob");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/config");
        request.Headers.Add("Remote-User", "carol");
        using var byToken = await bearer.SendAsync(request, Cancel);
        using var signOut = new HttpRequestMessage(HttpMethod.Post, $"{V1}/session/logout");
        signOut.Headers.Add("Remote-User", "bob");
        using var signedOut = await browser.SendAsync(signOut, Cancel);
        var answer = (await signedOut.Content.ReadFromJsonAsync<SessionInfo>(TokenClients.Json, Cancel))!;

        Assert.AreEqual(HttpStatusCode.OK, byToken.StatusCode);
        Assert.IsFalse(byToken.Headers.Contains("Set-Cookie"), "no session for the header's person");
        Assert.AreEqual("https://auth.example.com/logout", answer.SignOutAddress);
        Assert.IsNull(answer.User);
    }

    private async Task<WebApplicationFactory<Program>> FactoryAsync(
        Action<IDictionary<string, string?>>? configure = null,
        bool enabled = true
    )
    {
        var factory = ApiClients.CreateFactory(_library, settings =>
        {
            Trust(settings);
            settings["Sfe:ProxySignIn:Enabled"] = enabled ? "true" : "false";
            configure?.Invoke(settings);
        });
        _disposables.Add(factory);
        (await ApiClients.SetUpAsync(factory, Cancel)).Dispose();
        return factory;
    }

    /// <summary>The proxy trusted, and proxy sign-in on.</summary>
    private static void Trust(IDictionary<string, string?> settings)
    {
        settings["Sfe:Security:TrustedProxies:0"] = Proxy;
        settings["Sfe:ProxySignIn:Enabled"] = "true";
    }

    private HttpClient Browser(WebApplicationFactory<Program> factory, string address)
    {
        var client = ApiClients.CreateFrom(factory, address);
        _disposables.Add(client);
        return client;
    }

    private async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        _disposables.Add(admin);
        return admin;
    }

    private async Task<UserInfo> CreateUserAsync(WebApplicationFactory<Program> factory, string name)
    {
        var admin = await AdminAsync(factory);
        var users = await TokenClients.GroupAsync(admin, BuiltInGroup.Users, Cancel);
        return await TokenClients.CreateUserAsync(admin, name, [users.Id], Cancel);
    }

    private async Task UpdateUserAsync(WebApplicationFactory<Program> factory, int id, UserInput input)
    {
        var admin = await AdminAsync(factory);
        using var response = await admin.PutAsJsonAsync($"{V1}/access/users/{id}", input, TokenClients.Json, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
    }

    private async Task<GroupInfo> CreateGroupAsync(HttpClient admin, GroupInput input)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/access/groups", input, TokenClients.Json, Cancel);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<GroupInfo>(TokenClients.Json, Cancel))!;
    }

    /// <summary>The session as a request naming <paramref name="user"/> in the proxy's headers sees it.</summary>
    private async Task<SessionInfo> SessionAsync(
        HttpClient client,
        string? user,
        string? groups = null,
        string? email = null
    )
    {
        using var response = await SendAsync(client, $"{V1}/session", user, groups, email);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<SessionInfo>(TokenClients.Json, Cancel))!;
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string url,
        string? user,
        string? groups = null,
        string? email = null
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (user is not null)
            request.Headers.Add("Remote-User", user);
        if (groups is not null)
            request.Headers.Add("Remote-Groups", groups);
        if (email is not null)
            request.Headers.Add("Remote-Email", email);
        return client.SendAsync(request, Cancel);
    }

    private Task<AccessDbContext> Db(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>().CreateDbContextAsync(Cancel);
}
