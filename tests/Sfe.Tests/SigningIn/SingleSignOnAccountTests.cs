using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Which SFE account a provider's person signs in as (agents/docs/features/single-sign-on.md §5): linking by a
/// confirmed and verified address only when allowed, never to a server administrator nor an address two accounts
/// share; links kept per issuer; the second step left to the provider for single sign-on sessions.
/// </summary>
[TestClass]
public sealed class SingleSignOnAccountTests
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
    public async Task AVerifiedAddressLinksTheOneLocalAccountHavingItWhichKeepsItsPasswordAndSkipsSfesSecondStep()
    {
        await using (var before = await LinkingFactoryAsync())
        {
            await CreateAsync(
                await AdminAsync(before),
                new UserInput("bob", Password: "bob-long-password", Email: "Bob@Example.com")
            );
        }
        // The same server once a second step is required of everyone with a local account.
        var factory = SingleSignOnBrowser.Factory(_library, _provider, settings =>
        {
            settings["Sfe:SingleSignOn:CreateAccounts"] = "false";
            settings["Sfe:SingleSignOn:LinkByEmail"] = "true";
            settings["Sfe:Security:RequireSecondStep"] = "Everyone";
        });
        _disposables.Add(factory);

        var browser = new SingleSignOnBrowser(factory);
        _disposables.Add(browser);
        var landed = await browser.SignInAsync(_provider, Bob(verified: true), Cancel);
        var session = (await browser.Client.GetFromJsonAsync<SessionInfo>($"{V1}/session", TokenClients.Json, Cancel))!;
        using var browse = await browser.Client.GetAsync($"{V1}/me/sessions", Cancel);
        var password = await ApiClients.SignInAsync(factory, "bob", "bob-long-password", Cancel);
        _disposables.Add(password);
        using var refused = await password.GetAsync($"{V1}/me/sessions", Cancel);

        Assert.AreEqual("/browse", landed);
        Assert.AreEqual(("bob", true), (session.User!.UserName, session.User.Local));
        Assert.AreEqual(HttpStatusCode.OK, browse.StatusCode, "the provider asked for its own second step");
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode, "a password sign-in still needs SFE's");
        await using var db = await Db(factory);
        var bob = await db.Users.SingleAsync(u => u.UserName == "bob", Cancel);
        Assert.AreEqual(bob.Id, (await db.ExternalLogins.SingleAsync(Cancel)).UserId);
        Assert.AreEqual(UserAccount.LocalSource, bob.Source);
    }

    [TestMethod]
    public async Task NoLinkWithoutVerificationOrPermissionNorToAnAdministratorOrASharedAddress()
    {
        var factory = await LinkingFactoryAsync();
        var admin = await AdminAsync(factory);
        await CreateAsync(admin, new UserInput("bob", Password: "bob-long-password", Email: "bob@example.com"));
        await CreateAsync(
            admin,
            new UserInput("boss", Password: "boss-long-password-1", IsServerAdmin: true, Email: "boss@example.com")
        );
        await CreateAsync(admin, new UserInput("kid1", Password: "kid1-long-password", Email: "home@example.com"));
        await CreateAsync(admin, new UserInput("kid2", Password: "kid2-long-password", Email: "home@example.com"));

        var unverified = await SignInAsync(factory, Bob(verified: false));
        var administrator = await SignInAsync(factory, new FakePerson("boss-subject", "boss@example.com", true));
        var shared = await SignInAsync(factory, new FakePerson("home-subject", "home@example.com", true));
        int links;
        await using (var before = await Db(factory))
            links = await before.ExternalLogins.CountAsync(Cancel);
        await using var off = SingleSignOnBrowser.Factory(_library, _provider);
        var notAllowed = await new SingleSignOnBrowser(off).SignInAsync(
            _provider,
            Bob(verified: true),
            Cancel,
            start: "?return=/"
        );

        Assert.AreEqual("/login?sso=no-account", unverified);
        Assert.AreEqual("/login?sso=no-account", administrator);
        Assert.AreEqual("/login?sso=no-account", shared);
        Assert.AreEqual(0, links);
        await using var db = await Db(factory);
        Assert.AreEqual("/", notAllowed, "accounts are created there, so Bob gets a new one, not Bob's");
        Assert.AreEqual(1, await db.Users.CountAsync(u => u.UserName == "bob", Cancel));
    }

    [TestMethod]
    public async Task ALinkIsKeptPerIssuerAndAnAccountGetsOneLinkPerProvider()
    {
        var factory = await LinkingFactoryAsync();
        var admin = await AdminAsync(factory);
        await CreateAsync(admin, new UserInput("bob", Password: "bob-long-password", Email: "bob@example.com"));
        await SignInAsync(factory, Bob(verified: true));
        var accounts = factory.Services.GetRequiredService<SingleSignOnAccounts>();
        var options = new SingleSignOnOptions { LinkByEmail = true };

        var sameIssuer = await accounts.SignInAsync(Identity(FakeOidcProvider.Issuer, "bob-subject"), options, Cancel);
        var otherIssuer = await Assert.ThrowsExactlyAsync<SingleSignOnException>(() =>
            accounts.SignInAsync(Identity("https://other.test", "bob-subject", "nobody@example.com"), options, Cancel)
        );
        var secondPerson = await Assert.ThrowsExactlyAsync<SingleSignOnException>(() =>
            accounts.SignInAsync(Identity(FakeOidcProvider.Issuer, "another-subject"), options, Cancel)
        );

        Assert.AreEqual("bob", sameIssuer.UserName);
        Assert.AreEqual(SingleSignOnError.NoAccount, otherIssuer.Error);
        Assert.AreEqual(SingleSignOnError.NoAccount, secondPerson.Error);
        StringAssert.Contains(secondPerson.Message, "linked to another account of the provider");
    }

    private async Task<WebApplicationFactory<Program>> LinkingFactoryAsync()
    {
        var factory = SingleSignOnBrowser.Factory(_library, _provider, settings =>
        {
            settings["Sfe:SingleSignOn:CreateAccounts"] = "false";
            settings["Sfe:SingleSignOn:LinkByEmail"] = "true";
        });
        _disposables.Add(factory);
        (await ApiClients.SetUpAsync(factory, Cancel)).Dispose();
        return factory;
    }

    private async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var admin = await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        _disposables.Add(admin);
        return admin;
    }

    /// <summary>
    /// A local account made by the administrator (its address confirmed at once), in the Users group.
    /// </summary>
    private async Task CreateAsync(HttpClient admin, UserInput input)
    {
        var groups = (await admin.GetFromJsonAsync<List<GroupInfo>>($"{V1}/access/groups", TokenClients.Json, Cancel))!;
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Id;
        using var response = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            input with
            {
                GroupIds = [users],
            },
            TokenClients.Json,
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
    }

    private async Task<string> SignInAsync(WebApplicationFactory<Program> factory, FakePerson person)
    {
        var browser = new SingleSignOnBrowser(factory, $"198.51.100.{_disposables.Count + 1}");
        _disposables.Add(browser);
        return await browser.SignInAsync(_provider, person, Cancel);
    }

    private static FakePerson Bob(bool verified) => new("bob-subject", "bob@EXAMPLE.com", verified, "bobby");

    private static OidcIdentity Identity(string issuer, string subject, string email = "bob@example.com") =>
        new(issuer, subject, null, null, email, true, []);

    private Task<AccessDbContext> Db(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>().CreateDbContextAsync(Cancel);
}
