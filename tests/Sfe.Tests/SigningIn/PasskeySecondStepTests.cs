using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.PasskeyCalls;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// A passkey as the second step after a password (agents/docs/features/passkeys.md): once an account has one, its
/// password alone signs nobody in; one of its passkeys finishes the sign-in, another account's doesn't; it meets
/// <c>RequireSecondStep</c>; an administrator's reset removes the passkeys; an updated install gets the table.
/// </summary>
[TestClass]
public sealed class PasskeySecondStepTests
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
        _factory = Factory();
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
    public async Task AfterThePasswordOneOfTheAccountsPasskeysFinishesTheSignIn()
    {
        var (sam, account) = await AccountAsync("sam");
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);
        var (_, ann) = await AccountAsync("ann");
        var annsKey = Keep(Authenticator());
        await AddOkAsync(ann, annsKey, "ann-password", Token);
        var browser = Browser();

        var answer = await PasswordAsync(browser, "sam");
        var ticket = answer["secondStep"]!.GetValue<string>();
        var before = await ConfigStatusAsync(browser);
        var (otherOptions, _) = await SecondStepOptionsAsync(browser, ticket);
        var (wrong, _, _) = await SecondStepAsync(browser, ticket, annsKey.Get(otherOptions!));
        var (options, _) = await SecondStepOptionsAsync(browser, ticket);
        key.UserVerified = false;
        var (done, body, text) = await SecondStepAsync(browser, ticket, key.Get(options!));

        Assert.IsTrue(answer["secondStepPasskey"]!.GetValue<bool>());
        Assert.IsFalse(answer["secondStepCode"]!.GetValue<bool>());
        Assert.AreEqual(HttpStatusCode.Unauthorized, before, "The password alone signs nobody in");
        Assert.AreEqual("preferred", options!["userVerification"]!.GetValue<string>());
        Assert.HasCount(1, options["allowCredentials"]!.AsArray(), "Only the account's own passkeys");
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong, "Another account's passkey");
        Assert.AreEqual(HttpStatusCode.OK, done, text);
        Assert.AreEqual(sam.Id, body!["user"]!["id"]!.GetValue<int>());
        Assert.AreEqual(HttpStatusCode.OK, await ConfigStatusAsync(browser));
    }

    [TestMethod]
    public async Task APasskeyMeetsARequiredSecondStep()
    {
        await using var required = Factory(s => s["Sfe:Security:RequireSecondStep"] = "Everyone");
        var (_, account) = await AccountAsync("sam", required);
        var refusedBefore = await BrowseStatusAsync(account);
        var listed = await account.GetAsync($"{V1}/me/passkeys", Token);

        await AddOkAsync(account, Keep(Authenticator()), "sam-password", Token);

        Assert.AreEqual(HttpStatusCode.Forbidden, refusedBefore);
        Assert.AreEqual(HttpStatusCode.OK, listed.StatusCode, "Its passkeys stay reachable to set one up");
        Assert.AreEqual(HttpStatusCode.OK, await BrowseStatusAsync(account));
    }

    [TestMethod]
    public async Task AnAdministratorWithAPasskeyHasASecondStepForTheExposureCheck()
    {
        var steps = _factory.Services.GetRequiredService<SecondSteps>();
        var before = await steps.AdministratorsWithoutAsync(Token);

        await AddOkAsync(_admin, Keep(Authenticator()), ApiClients.AdminPassword, Token);

        Assert.AreEqual(1, before);
        Assert.AreEqual(0, await steps.AdministratorsWithoutAsync(Token));
    }

    [TestMethod]
    public async Task AnAdministratorsResetRemovesThePasskeys()
    {
        var (sam, account) = await AccountAsync("sam");
        var key = Keep(Authenticator());
        await AddOkAsync(account, key, "sam-password", Token);

        using var reset = await _admin.DeleteAsync($"{V1}/access/users/{sam.Id}/second-step", Token);
        var plain = await PasswordAsync(Browser(), "sam");
        var (signedIn, _, _) = await SignInWithAsync(Browser(), key, Token);

        Assert.AreEqual(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.IsNull(plain["secondStep"]?.GetValue<string>(), "The password alone signs in again");
        Assert.AreEqual(HttpStatusCode.BadRequest, signedIn, "The passkey went with the reset");
    }

    [TestMethod]
    public async Task AnUpdatedInstallGetsThePasskeysTable()
    {
        TestLibrary.RequireSqlite();
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Token);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                DROP TABLE "Passkeys";
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Token);
        }

        await using var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var admin = Keep(await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var key = Keep(Authenticator());
        await AddOkAsync(admin, key, ApiClients.AdminPassword, Token);
        var (signedIn, _, text) = await SignInWithAsync(Browser(updated), key, Token);

        Assert.AreEqual(HttpStatusCode.OK, signedIn, text);
    }

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null) =>
        ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:PublicAddress"] = Origin;
            settings["Sfe:Security:SignInsPerMinute"] = "200";
            configure?.Invoke(settings);
        });

    private async Task<(UserInfo User, HttpClient Account)> AccountAsync(
        string name,
        WebApplicationFactory<Program>? factory = null
    )
    {
        var user = await CreateUserAsync(
            _admin,
            name,
            [(await GroupAsync(_admin, BuiltInGroup.Users, Token)).Id],
            Token
        );
        var account = Keep(await ApiClients.SignInAsync(factory ?? _factory, name, $"{name}-password", Token));
        return (user, account);
    }

    private async Task<JsonObject> PasswordAsync(HttpClient browser, string name)
    {
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest(name, $"{name}-password"),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode, await answer.Content.ReadAsStringAsync(Token));
        return (await answer.Content.ReadFromJsonAsync<JsonObject>(Token))!;
    }

    private async Task<(JsonObject? Options, string Text)> SecondStepOptionsAsync(HttpClient browser, string ticket)
    {
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/second-step/passkey/options",
            new { ticket },
            Token
        );
        var (status, body, text) = await ReadAsync(answer, Token);
        Assert.AreEqual(HttpStatusCode.OK, status, text);
        return (body, text);
    }

    private async Task<(HttpStatusCode Status, JsonObject? Body, string Text)> SecondStepAsync(
        HttpClient browser,
        string ticket,
        JsonObject credential
    )
    {
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/second-step/passkey",
            new JsonObject { ["ticket"] = ticket, ["credential"] = credential },
            Token
        );
        return await ReadAsync(answer, Token);
    }

    private HttpClient Browser(WebApplicationFactory<Program>? factory = null) =>
        Keep(ApiClients.CreateFrom(factory ?? _factory, "198.51.100.31"));

    private T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }

    /// <summary>A route that <c>RequireSecondStep</c> closes (the configuration stays open).</summary>
    private async Task<HttpStatusCode> BrowseStatusAsync(HttpClient browser)
    {
        using var answer = await browser.GetAsync($"{V1}/browse", Token);
        return answer.StatusCode;
    }

    private async Task<HttpStatusCode> ConfigStatusAsync(HttpClient browser)
    {
        using var answer = await browser.GetAsync($"{V1}/config", Token);
        return answer.StatusCode;
    }
}
