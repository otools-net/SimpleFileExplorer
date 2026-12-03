using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// A new password asked by an administrator (plan 4.1): the account's session reaches only what changes it until it
/// does; access tokens go on; a password set without the tick, or a guest's, asks for nothing; an install of before
/// gets the column empty.
/// </summary>
[TestClass]
public sealed class PasswordChangeRequiredTests
{
    private const string Given = "given-by-admin-1";

    private TestLibrary _library = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        _library.Dispose();
    }

    [TestMethod]
    public async Task TheAccountReachesOnlyWhatChangesItsPasswordUntilItDoes()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var users = await TokenClients.GroupAsync(admin, BuiltInGroup.Users, Cancel);
        var ann = await TokenClients.CreateUserAsync(admin, "ann", [users.Id], Cancel);
        var token = await TokenClients.CreateAsync(factory, ann.Id, new AccessTokenDraft("script"), Cancel);
        var asked = await UpdateAsync(
            admin,
            ann.Id,
            new UserInput("ann", Password: Given, GroupIds: [users.Id], AskPasswordChange: true)
        );
        var session = await ApiClients.SignInAsync(factory, "ann", Given, Cancel);

        var info = await TokenClients.GetAsync<SessionInfo>(session, $"{V1}/session", Cancel);
        using var refused = await session.GetAsync($"{V1}/browse", Cancel);
        using var config = await session.GetAsync($"{V1}/config", Cancel);
        using var byToken = await TokenClients.Bearer(factory, token.Secret).GetAsync($"{V1}/browse", Cancel);
        using var changed = await session.PutAsJsonAsync(
            $"{V1}/session/password",
            new PasswordChange(Given, "anns-own-password-2"),
            Cancel
        );
        using var afterwards = await session.GetAsync($"{V1}/browse", Cancel);
        var after = await TokenClients.GetAsync<SessionInfo>(session, $"{V1}/session", Cancel);

        Assert.IsNotNull(asked.PasswordChangeAsked);
        Assert.IsTrue(info.PasswordChangeRequired);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Cancel), ProblemTypes.PasswordChangeRequired);
        Assert.AreEqual(HttpStatusCode.OK, config.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, byToken.StatusCode, "access tokens are not concerned");
        Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode, await changed.Content.ReadAsStringAsync(Cancel));
        Assert.AreEqual(HttpStatusCode.OK, afterwards.StatusCode);
        Assert.IsFalse(after.PasswordChangeRequired);
    }

    [TestMethod]
    public async Task APasswordSetWithoutTheTickOrAGuestsAsksForNothing()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var users = await TokenClients.GroupAsync(admin, BuiltInGroup.Users, Cancel);
        var ann = await TokenClients.CreateUserAsync(admin, "ann", [users.Id], Cancel);
        var guest = await TokenClients.CreateUserAsync(admin, "tv", [users.Id], Cancel);

        var asked = await UpdateAsync(admin, ann.Id, new UserInput("ann", Password: Given, AskPasswordChange: true));
        var setAgain = await UpdateAsync(admin, ann.Id, new UserInput("ann", Password: Given));
        var guestAsked = await UpdateAsync(
            admin,
            guest.Id,
            new UserInput("tv", Password: Given, Kind: UserKind.Guest, AskPasswordChange: true)
        );

        Assert.IsNotNull(asked.PasswordChangeAsked);
        Assert.IsNull(setAgain.PasswordChangeAsked);
        Assert.IsNull(guestAsked.PasswordChangeAsked);
    }

    /// <summary>An install of before 4.1 has no column: SQLite gets it at start, empty for every account.</summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheColumnEmpty()
    {
        TestLibrary.RequireSqlite();
        int annId;
        await using (var factory = ApiClients.CreateFactory(_library))
        {
            var admin = await ApiClients.SetUpAsync(factory, Cancel);
            annId = (await TokenClients.CreateUserAsync(admin, "ann", [], Cancel)).Id;
        }
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                ALTER TABLE "Users" DROP COLUMN "PasswordChangeAsked";
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '2.0.0-beta.1'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await using var updated = ApiClients.CreateFactory(_library);
        await ApiClients.MigrateAsync(updated, Cancel);
        var signedIn = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        var kept = await UpdateAsync(signedIn, annId, new UserInput("ann"));
        var asked = await UpdateAsync(signedIn, annId, new UserInput("ann", Password: Given, AskPasswordChange: true));

        Assert.IsNull(kept.PasswordChangeAsked);
        Assert.IsNotNull(asked.PasswordChangeAsked);
    }

    private async Task<UserInfo> UpdateAsync(HttpClient admin, int id, UserInput input)
    {
        using var response = await admin.PutAsJsonAsync($"{V1}/access/users/{id}", input, TokenClients.Json, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;
    }
}
