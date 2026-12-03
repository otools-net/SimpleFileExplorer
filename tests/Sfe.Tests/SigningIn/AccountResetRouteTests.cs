using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using MimeKit;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// <c>POST access/users/{id}/password-reset</c> (plan 4.2): a code an administrator hands over, or one mailed whatever
/// ResetFor says; the account sets its own password with it on the sign-in page's route; within the rule of passwords.
/// </summary>
[TestClass]
public sealed class AccountResetRouteTests
{
    private const string NewPassword = "anns-own-password-2";

    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-account-reset-" + Guid.NewGuid().ToString("N"));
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
    public async Task ACodeHandedOverSetsThePasswordTheAccountChoosesOnce()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await TokenClients.CreateUserAsync(admin, "ann", [], Cancel);
        using var visitor = ApiClients.Create(factory);

        var made = await ResetAsync(admin, ann.Id, byMail: false);
        using var byMail = await admin.PostAsJsonAsync(
            $"{V1}/access/users/{ann.Id}/password-reset",
            new AccountResetInput(true),
            Cancel
        );
        using var done = await CompleteAsync(visitor, "ann", made.Code!);
        using var again = await CompleteAsync(visitor, "ann", made.Code!);

        Assert.IsFalse(made.Sent);
        Assert.IsGreaterThan(DateTime.UtcNow.AddHours(23), made.Expires!.Value);
        Assert.AreEqual(HttpStatusCode.Conflict, byMail.StatusCode, "no address, no mail");
        Assert.AreEqual((HttpStatusCode.NoContent, HttpStatusCode.BadRequest), (done.StatusCode, again.StatusCode));
        await ApiClients.SignInAsync(factory, "ann", NewPassword, Cancel);
    }

    [TestMethod]
    public async Task AnAdministratorMailsACodeEvenWhenAccountsMayNotAskThemselves()
    {
        await using var factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Folder";
            settings["Sfe:Mail:Folder"] = _mailFolder;
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
            settings["Sfe:Mail:ResetFor"] = "Nobody";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        using var created = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("ann", Password: "ann-password-1", Email: "ann@example.com"),
            TokenClients.Json,
            Cancel
        );
        var ann = (await created.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;

        var made = await ResetAsync(admin, ann.Id, byMail: true);
        var message = await MailAsync();
        var body = message.TextBody ?? "";
        var code = System.Text.RegularExpressions.Regex.Match(body, "[A-Z2-9]{4}(-[A-Z2-9]{4}){3}").Value;
        using var done = await CompleteAsync(ApiClients.Create(factory), "ann", code);

        Assert.AreEqual(new AccountResetMade(true), made);
        Assert.AreEqual(HttpStatusCode.NoContent, done.StatusCode);
    }

    [TestMethod]
    public async Task ASpacesAdministratorCannotResetAServerAdministrator()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var administrators = await TokenClients.GroupAsync(admin, BuiltInGroup.Administrators, Cancel);
        await TokenClients.CreateUserAsync(admin, "keeper", [administrators.Id], Cancel);
        var keeper = await ApiClients.SignInAsync(factory, "keeper", "keeper-password", Cancel);
        var adminId = (await TokenClients.GetAsync<List<UserInfo>>(admin, $"{V1}/access/users", Cancel))
            .Single(u => u.UserName == ApiClients.AdminName)
            .Id;

        using var refused = await keeper.PostAsJsonAsync(
            $"{V1}/access/users/{adminId}/password-reset",
            new AccountResetInput(false),
            Cancel
        );

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    private async Task<AccountResetMade> ResetAsync(HttpClient admin, int id, bool byMail)
    {
        using var response = await admin.PostAsJsonAsync(
            $"{V1}/access/users/{id}/password-reset",
            new AccountResetInput(byMail),
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<AccountResetMade>(TokenClients.Json, Cancel))!;
    }

    private Task<HttpResponseMessage> CompleteAsync(HttpClient client, string name, string code) =>
        client.PostAsJsonAsync(
            $"{V1}/session/password-reset/complete",
            new PasswordResetCompletion(name, code, NewPassword),
            Cancel
        );

    private async Task<MimeMessage> MailAsync()
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < until)
        {
            if (Directory.Exists(_mailFolder) && Directory.GetFiles(_mailFolder, "*.eml") is [var file])
                return await MailFiles.LoadAsync(file, Cancel);
            await Task.Delay(50, Cancel);
        }
        Assert.Fail("No message was written.");
        return null!;
    }
}
