using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using MimeKit;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// An administrator resets an account's second step (plan 4.3): with a new one asked, the account reaches only what
/// sets one up until it does; the account's address is told of that and of a password an administrator set; an
/// install of before gets the column empty.
/// </summary>
[TestClass]
public sealed class SecondStepResetTests
{
    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-second-step-reset-" + Guid.NewGuid().ToString("N"));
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
    public async Task ANewSecondStepAskedIsTheOnlyThingTheAccountReachesUntilItIsSetUp()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await AnnAsync(admin);
        var session = await ApiClients.SignInAsync(factory, "ann", "ann-password", Cancel);
        await TurnOnAsync(session);

        using var reset = await admin.DeleteAsync($"{V1}/access/users/{ann.Id}/second-step?askNew=true", Cancel);
        var annAfter = await ApiClients.SignInAsync(factory, "ann", "ann-password", Cancel);
        using var refused = await annAfter.GetAsync($"{V1}/browse", Cancel);
        var asked = await UserAsync(admin, ann.Id);
        await TurnOnAsync(annAfter);
        using var afterwards = await annAfter.GetAsync($"{V1}/browse", Cancel);
        var notice = (await MailsAsync(1)).Single();

        Assert.AreEqual(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Cancel), ProblemTypes.SecondStepRequired);
        Assert.IsNotNull(asked.SecondStepAsked);
        Assert.AreEqual(HttpStatusCode.OK, afterwards.StatusCode);
        Assert.IsNull((await UserAsync(admin, ann.Id)).SecondStepAsked);
        Assert.AreEqual(AccountEmailNotices.SecondStepResetSubject, notice.Subject);
        StringAssert.Contains(notice.TextBody, "set up a new one at the next sign-in");
    }

    [TestMethod]
    public async Task ANewOneMayBeAskedOfAnAccountWithoutOne()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await AnnAsync(admin);

        using var nothing = await admin.DeleteAsync($"{V1}/access/users/{ann.Id}/second-step", Cancel);
        using var asked = await admin.DeleteAsync($"{V1}/access/users/{ann.Id}/second-step?askNew=true", Cancel);

        Assert.AreEqual((HttpStatusCode.NotFound, HttpStatusCode.NoContent), (nothing.StatusCode, asked.StatusCode));
        Assert.IsNotNull((await UserAsync(admin, ann.Id)).SecondStepAsked);
    }

    [TestMethod]
    public async Task APasswordSetByAnAdministratorIsToldToTheAccountsAddress()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await AnnAsync(admin);

        using var set = await admin.PutAsJsonAsync(
            $"{V1}/access/users/{ann.Id}",
            new UserInput("ann", Password: "given-by-admin-1", AskPasswordChange: true),
            TokenClients.Json,
            Cancel
        );
        var notice = (await MailsAsync(1)).Single();

        Assert.AreEqual(HttpStatusCode.OK, set.StatusCode);
        Assert.AreEqual(("ann@example.com", AccountEmailNotices.PasswordChangedSubject), (To(notice), notice.Subject));
        StringAssert.Contains(notice.TextBody, "choose your own password at the next sign-in");
    }

    /// <summary>An install of before 4.3 has no column: SQLite gets it at start, empty for every account.</summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheColumnEmpty()
    {
        TestLibrary.RequireSqlite();
        int annId;
        await using (var factory = ApiClients.CreateFactory(_library))
            annId = (await AnnAsync(await ApiClients.SetUpAsync(factory, Cancel))).Id;
        await using (var connection = new SqliteConnection(_library.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                ALTER TABLE "Users" DROP COLUMN "SecondStepAsked";
                UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '2.0.0-beta.1'
                WHERE "Key" = '{ServerProperty.VersionKey}';
                PRAGMA wal_checkpoint(TRUNCATE);
                """;
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await using var updated = ApiClients.CreateFactory(_library);
        await ApiClients.MigrateAsync(updated, Cancel);
        var signedIn = await ApiClients.SignInAsync(updated, ApiClients.AdminName, ApiClients.AdminPassword, Cancel);
        var before = await UserAsync(signedIn, annId);
        using var asked = await signedIn.DeleteAsync($"{V1}/access/users/{annId}/second-step?askNew=true", Cancel);

        Assert.IsNull(before.SecondStepAsked);
        Assert.IsNotNull((await UserAsync(signedIn, annId)).SecondStepAsked);
    }

    /// <summary>Ann, of Users, with a confirmed address; her password "ann-password".</summary>
    private async Task<UserInfo> AnnAsync(HttpClient admin)
    {
        var users = await TokenClients.GroupAsync(admin, BuiltInGroup.Users, Cancel);
        using var response = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("ann", Password: "ann-password", GroupIds: [users.Id], Email: "ann@example.com"),
            TokenClients.Json,
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;
    }

    private async Task TurnOnAsync(HttpClient client)
    {
        using var setup = await client.PostAsync($"{V1}/me/second-step", null, Cancel);
        var secret = Base32.Decode(
            (await setup.Content.ReadFromJsonAsync<JsonObject>(Cancel))!["secret"]!.GetValue<string>()
        )!;
        using var confirmed = await client.PostAsJsonAsync(
            $"{V1}/me/second-step/confirm",
            new { code = Totp.Code(secret, Totp.StepOf(DateTimeOffset.UtcNow)) },
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.OK, confirmed.StatusCode, await confirmed.Content.ReadAsStringAsync(Cancel));
    }

    private async Task<UserInfo> UserAsync(HttpClient admin, int id) =>
        (await TokenClients.GetAsync<List<UserInfo>>(admin, $"{V1}/access/users", Cancel)).Single(u => u.Id == id);

    private static string To(MimeMessage message) => message.To.Mailboxes.Single().Address;

    private WebApplicationFactory<Program> MailFactory() => ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Folder";
            settings["Sfe:Mail:Folder"] = _mailFolder;
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
        });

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
}
