using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// Administration › System › Single sign-on: the settings (<c>singleSignOn.*</c>, server level), the client secret
/// (write-only, sessions only), the provider's test, the routes kept for server administrators, and an install
/// updated from before the table.
/// </summary>
[TestClass]
public sealed class SingleSignOnSetupTests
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
    public async Task TheSettingsAreCheckedSavedAndTurnTheButtonOnWithTheSecretTypedOnThePage()
    {
        var factory = Factory(settings =>
        {
            settings["Sfe:SingleSignOn:Enabled"] = "false";
            settings["Sfe:SingleSignOn:ClientSecret"] = "";
            settings["Sfe:PublicAddress"] = "";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        _disposables.Add(admin);

        var before = await StatusAsync(admin);
        using var wrong = await PatchAsync(
            admin,
            new() { ["singleSignOn.issuer"] = "http://idp.test", ["singleSignOn.groupsClaim"] = "two words" }
        );
        using var saved = await PatchAsync(
            admin,
            new()
            {
                ["singleSignOn.enabled"] = true,
                ["singleSignOn.name"] = " Fake ID ",
                ["singleSignOn.issuer"] = FakeOidcProvider.Issuer + "/",
                ["singleSignOn.clientId"] = FakeOidcProvider.ClientId,
                ["singleSignOn.scopes"] = "  openid   email ",
                ["publicAddress"] = SingleSignOnBrowser.PublicAddress,
            }
        );
        using var secret = await admin.PutAsJsonAsync(
            $"{V1}/sso/secret",
            new ClientSecretInput(FakeOidcProvider.Secret),
            Cancel
        );
        var after = await StatusAsync(admin);
        var text = await admin.GetStringAsync($"{V1}/sso", Cancel);
        var browser = new SingleSignOnBrowser(factory);
        _disposables.Add(browser);
        var landed = await browser.SignInAsync(_provider, new FakePerson("ann-subject", UserName: "ann"), Cancel);

        Assert.AreEqual(
            (false, "Single sign-on is off.", SingleSignOnStatusView.NoSecret),
            (before.On, before.Problem, before.Secret)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        var errors = await wrong.Content.ReadAsStringAsync(Cancel);
        StringAssert.Contains(errors, "singleSignOn.issuer");
        StringAssert.Contains(errors, "singleSignOn.groupsClaim");
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        Assert.AreEqual(HttpStatusCode.NoContent, secret.StatusCode);
        Assert.AreEqual((true, null, SingleSignOnStatusView.SecretOnPage), (after.On, after.Problem, after.Secret));
        Assert.AreEqual(SingleSignOnBrowser.PublicAddress + "/api/session/sso/callback", after.RedirectUri);
        Assert.DoesNotContain(FakeOidcProvider.Secret, text);
        Assert.AreEqual("/browse", landed, "the secret typed on the page is the one sent");
        Assert.AreEqual("openid email", _provider.TokenRequests.Count == 1 ? Scopes(factory) : null);
    }

    [TestMethod]
    public async Task ASecretInTheConfigurationIsSaidNeverShownAndWins()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        _disposables.Add(admin);

        using var typed = await admin.PutAsJsonAsync($"{V1}/sso/secret", new ClientSecretInput("typed"), Cancel);
        using var empty = await admin.PutAsJsonAsync($"{V1}/sso/secret", new ClientSecretInput(" "), Cancel);
        var status = await StatusAsync(admin);
        using var removed = await admin.DeleteAsync($"{V1}/sso/secret", Cancel);
        var secrets = factory.Services.GetRequiredService<ClientSecret>();

        Assert.AreEqual(HttpStatusCode.NoContent, typed.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.AreEqual(SingleSignOnStatusView.SecretInConfiguration, status.Secret);
        Assert.AreEqual(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.IsNull(secrets.Get());
    }

    [TestMethod]
    public async Task TheTestReadsTheProviderAndTellsAMixedUpIssuer()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        _disposables.Add(admin);

        var good = await TestAsync(admin);
        _provider.DiscoveryIssuer = "https://other.test";
        var mixedUp = await TestAsync(admin);
        _provider.DiscoveryIssuer = FakeOidcProvider.Issuer;
        var browser = new SingleSignOnBrowser(factory);
        _disposables.Add(browser);
        using var start = await browser.Client.GetAsync($"{V1}/session/sso/start", Cancel);

        Assert.IsTrue(good.Ok, good.Error);
        Assert.HasCount(3, good.Passed);
        StringAssert.Contains(good.Passed[0], FakeOidcProvider.Issuer);
        Assert.IsFalse(mixedUp.Ok);
        StringAssert.Contains(mixedUp.Error, "another issuer");
        Assert.AreEqual(HttpStatusCode.Redirect, start.StatusCode);
    }

    [TestMethod]
    public async Task OnlyServerAdministratorsReachTheRoutes()
    {
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        _disposables.Add(admin);
        var groups = (await admin.GetFromJsonAsync<List<GroupInfo>>($"{V1}/access/groups", TokenClients.Json, Cancel))!;
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Id;
        using (
            await admin.PostAsJsonAsync(
                $"{V1}/access/users",
                new UserInput("sam", Password: "sam-long-password-12", GroupIds: [users]),
                TokenClients.Json,
                Cancel
            )
        ) { }
        var sam = await ApiClients.SignInAsync(factory, "sam", "sam-long-password-12", Cancel);
        _disposables.Add(sam);

        using var status = await sam.GetAsync($"{V1}/sso", Cancel);
        using var secret = await sam.PutAsJsonAsync($"{V1}/sso/secret", new ClientSecretInput("x"), Cancel);
        using var test = await sam.PostAsync($"{V1}/sso/test", null, Cancel);

        Assert.AreEqual(
            (HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
            (status.StatusCode, secret.StatusCode, test.StatusCode),
            "a space's administrator is not the server's"
        );
    }

    /// <summary>An install before 2.1 has no ExternalLogins table: the update adds it to the SQLite file.</summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTable()
    {
        TestLibrary.RequireSqlite();
        await using (var first = Factory())
            (await ApiClients.SetUpAsync(first, Cancel)).Dispose();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "ExternalLogins";
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.87.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Cancel);
        var browser = new SingleSignOnBrowser(updated);
        _disposables.Add(browser);
        var landed = await browser.SignInAsync(_provider, new FakePerson("ann-subject", UserName: "ann"), Cancel);

        Assert.AreEqual("/browse", landed);
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = SingleSignOnBrowser.Factory(_library, _provider, configure);
        _disposables.Add(factory);
        return factory;
    }

    private async Task<SingleSignOnStatusView> StatusAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<SingleSignOnStatusView>($"{V1}/sso", TokenClients.Json, Cancel))!;

    private async Task<SingleSignOnTestView> TestAsync(HttpClient client)
    {
        using var response = await client.PostAsync($"{V1}/sso/test", null, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SingleSignOnTestView>(TokenClients.Json, Cancel))!;
    }

    private Task<HttpResponseMessage> PatchAsync(HttpClient client, Dictionary<string, JsonNode?> values) =>
        client.PatchAsJsonAsync($"{V1}/settings?level=server", new SettingChanges(values, null, null), Cancel);

    private static string Scopes(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<SettingLayers>().ServerLevel().SingleSignOn.Scopes;
}
