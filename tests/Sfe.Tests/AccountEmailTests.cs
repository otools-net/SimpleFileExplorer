using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// The e-mail address of an account (plan 2.1): set by an administrator and confirmed at once, kept when not sent,
/// removed when empty, checked; an install of before 2.1 gets the columns empty.
/// </summary>
[TestClass]
public sealed class AccountEmailTests
{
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
    public async Task AnAdministratorSetsKeepsAndRemovesTheAddress()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var created = await CreateAsync(
            admin,
            new UserInput("ann", Password: "ann-password-1", Email: " ann@example.com ")
        );
        var renamed = await UpdateAsync(admin, created.Id, new UserInput("ann", DisplayName: "Ann"));
        var sameOtherCase = await UpdateAsync(admin, created.Id, new UserInput("ann", Email: "ANN@example.com"));
        var changed = await UpdateAsync(admin, created.Id, new UserInput("ann", Email: "ann@example.org"));
        var removed = await UpdateAsync(admin, created.Id, new UserInput("ann", Email: ""));

        Assert.AreEqual("ann@example.com", created.Email);
        Assert.IsNotNull(created.EmailConfirmed);
        Assert.AreEqual((created.Email, created.EmailConfirmed), (renamed.Email, renamed.EmailConfirmed));
        Assert.AreEqual((created.Email, created.EmailConfirmed), (sameOtherCase.Email, sameOtherCase.EmailConfirmed));
        Assert.AreEqual("ann@example.org", changed.Email);
        Assert.IsGreaterThanOrEqualTo(created.EmailConfirmed!.Value, changed.EmailConfirmed!.Value);
        Assert.AreEqual((null, null), (removed.Email, removed.EmailConfirmed));
    }

    [TestMethod]
    [DataRow("Ann <ann@example.com>")]
    [DataRow("ann@example.com, bob@example.com")]
    [DataRow("not an address")]
    public async Task AWrongAddressIsRefused(string email)
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var response = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("bob", Password: "bob-password-1", Email: email),
            TokenClients.Json,
            Cancel
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(Cancel), "email");
    }

    /// <summary>An install of before 2.1 has neither column: SQLite gets them at start, empty for every account.</summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheColumnsEmpty()
    {
        TestLibrary.RequireSqlite();
        int annId;
        await using (var factory = ApiClients.CreateFactory(_library))
        {
            var admin = await ApiClients.SetUpAsync(factory, Cancel);
            annId = (await CreateAsync(admin, new UserInput("ann", Password: "ann-password-1"))).Id;
        }
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                ALTER TABLE "Users" DROP COLUMN "Email";
                ALTER TABLE "Users" DROP COLUMN "EmailConfirmed";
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
        var set = await UpdateAsync(signedIn, annId, new UserInput("ann", Email: "ann@example.com"));

        Assert.AreEqual((null, null), (kept.Email, kept.EmailConfirmed));
        Assert.AreEqual("ann@example.com", set.Email);
    }

    private async Task<UserInfo> CreateAsync(HttpClient admin, UserInput input)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/access/users", input, TokenClients.Json, Cancel);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;
    }

    private async Task<UserInfo> UpdateAsync(HttpClient admin, int id, UserInput input)
    {
        using var response = await admin.PutAsJsonAsync($"{V1}/access/users/{id}", input, TokenClients.Json, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;
    }
}
