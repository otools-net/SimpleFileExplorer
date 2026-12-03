using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using MimeKit;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// The e-mail address of an account (plan 2.1): set by an administrator and confirmed at once, kept when not sent,
/// removed when empty, checked; an install of before 2.1 gets the columns empty. A change tells the old address
/// (plan 2.2).
/// </summary>
[TestClass]
public sealed class AccountEmailTests
{
    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-account-email-" + Guid.NewGuid().ToString("N"));
    }

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        _library.Dispose();
        if (Directory.Exists(_mailFolder))
            Directory.Delete(_mailFolder, recursive: true);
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

    [TestMethod]
    public async Task TheOldAddressIsToldWhenAnAdministratorChangesOrRemovesIt()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var ann = await CreateAsync(admin, new UserInput("ann", Password: "ann-password-1"));
        await UpdateAsync(admin, ann.Id, new UserInput("ann", Email: "ann@example.com"));
        await UpdateAsync(admin, ann.Id, new UserInput("ann", Email: "ANN@example.com"));
        await UpdateAsync(admin, ann.Id, new UserInput("ann", Email: "ann@example.org"));
        var changed = await MailsAsync(1);
        await UpdateAsync(admin, ann.Id, new UserInput("ann", Email: ""));
        var both = await MailsAsync(2);

        var notice = changed.Single();
        Assert.AreEqual("ann@example.com", notice.To.Mailboxes.Single().Address);
        Assert.AreEqual(AccountEmailNotices.ChangedSubject, notice.Subject);
        StringAssert.Contains(notice.TextBody, "“ann” was changed by an administrator");
        Assert.IsFalse(notice.TextBody.Contains("example.org", StringComparison.Ordinal), "the new address is named");
        var removal = both.Single(m => m.To.Mailboxes.Single().Address == "ann@example.org");
        StringAssert.Contains(removal.TextBody, "was removed by an administrator");
    }

    /// <summary>
    /// An install of before 2.1 has neither column: SQLite gets them at start, empty for every account.
    /// </summary>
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

    private WebApplicationFactory<Program> MailFactory() => ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Folder";
            settings["Sfe:Mail:Folder"] = _mailFolder;
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
        });

    /// <summary>
    /// The messages of the mail folder once there are <paramref name="count"/> (the queue sends them).
    /// </summary>
    private async Task<IReadOnlyList<MimeMessage>> MailsAsync(int count)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        string[] files;
        while ((files = Files()).Length < count && DateTime.UtcNow < until)
            await Task.Delay(50, Cancel);
        Assert.HasCount(count, files);
        var messages = new List<MimeMessage>();
        foreach (var file in files)
            messages.Add(await MailFiles.LoadAsync(file, Cancel));
        return messages;

        string[] Files() => Directory.Exists(_mailFolder) ? Directory.GetFiles(_mailFolder, "*.eml") : [];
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
