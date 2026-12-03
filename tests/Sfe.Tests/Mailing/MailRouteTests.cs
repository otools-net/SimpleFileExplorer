using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// <c>api/mail</c>: where e-mail stands, the SMTP password (write-only, sessions only), and the test message sent at
/// once with the SMTP server's answer.
/// </summary>
[TestClass]
public sealed class MailRouteTests
{
    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-mail-routes-" + Guid.NewGuid().ToString("N"));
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
    public async Task TheStatusSaysWhatIsMissingAndWhereThePasswordComesFrom()
    {
        await using var factory = ApiClients.CreateFactory(_library, settings =>
            settings["Sfe:Mail:Transport"] = "Smtp"
        );
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var before = await StatusAsync(admin);
        using var set = await admin.PutAsJsonAsync(
            $"{V1}/mail/password",
            new MailPasswordInput("app password"),
            Cancel
        );
        var typed = await StatusAsync(admin);
        var kept = factory.Services.GetRequiredService<MailPassword>().Get();
        using var removed = await admin.DeleteAsync($"{V1}/mail/password", Cancel);
        var after = await StatusAsync(admin);

        Assert.AreEqual(
            (MailTransport.Smtp, "No sender address is set for e-mail.", MailStatusView.NoPassword),
            (before.Transport, before.Problem, before.Password)
        );
        Assert.AreEqual(HttpStatusCode.NoContent, set.StatusCode);
        Assert.AreEqual(MailStatusView.PasswordOnPage, typed.Password);
        Assert.AreEqual("app password", kept);
        Assert.AreEqual(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.AreEqual(MailStatusView.NoPassword, after.Password);
        Assert.IsNull(after.Folder);
    }

    [TestMethod]
    public async Task APasswordInTheConfigurationIsSaidNeverShown()
    {
        await using var factory = ApiClients.CreateFactory(_library, settings =>
            settings["Sfe:Mail:Password"] = "configured-smtp-secret"
        );
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var text = await admin.GetStringAsync($"{V1}/mail", Cancel);
        using var empty = await admin.PutAsJsonAsync($"{V1}/mail/password", new MailPasswordInput(""), Cancel);

        StringAssert.Contains(text, MailStatusView.PasswordInConfiguration);
        Assert.DoesNotContain("configured-smtp-secret", text);
        Assert.AreEqual(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [TestMethod]
    public async Task ATestMessageIsWrittenAndItsFolderShown()
    {
        await using var factory = FolderFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var status = await StatusAsync(admin);
        var result = await TestAsync(admin, "ann@example.com");
        using var wrong = await admin.PostAsJsonAsync($"{V1}/mail/test", new MailTestInput("not an address"), Cancel);

        Assert.AreEqual((null, Path.GetFullPath(_mailFolder)), (status.Problem, status.Folder));
        Assert.AreEqual(new MailTestView(true, null), result);
        using var message = await MailFiles.LoadAsync(Directory.GetFiles(_mailFolder).Single(), Cancel);
        Assert.AreEqual(TestMails.Subject, message.Subject);
        Assert.AreEqual("ann@example.com", message.To.Mailboxes.Single().Address);
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [TestMethod]
    public async Task AFailedTestGivesTheErrorAsTheServerSaidIt()
    {
        await using var smtp = new FakeSmtpServer { RecipientReply = "550 5.1.1 Mailbox unavailable" };
        await using var factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Smtp";
            settings["Sfe:Mail:Host"] = "127.0.0.1";
            settings["Sfe:Mail:Port"] = $"{smtp.Port}";
            settings["Sfe:Mail:Security"] = "None";
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var result = await TestAsync(admin, "nobody@example.com");

        Assert.IsFalse(result.Sent);
        StringAssert.Contains(result.Error, "550");
        StringAssert.Contains(result.Error, "Mailbox unavailable");
    }

    [TestMethod]
    public async Task TestsAreLimitedToFiveAMinute()
    {
        await using var factory = FolderFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        for (var i = 0; i < RequestLimits.TestMailsPerMinute; i++)
            Assert.IsTrue((await TestAsync(admin, $"ann{i}@example.com")).Sent);
        using var sixth = await admin.PostAsJsonAsync($"{V1}/mail/test", new MailTestInput("ann@example.com"), Cancel);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    [TestMethod]
    public async Task OnlyServerAdministratorsAndThePasswordWithASessionOnly()
    {
        await using var factory = FolderFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var adminId = (await TokenClients.GetAsync<SessionInfo>(admin, $"{V1}/session", Cancel)).User!.Id;
        await TokenClients.CreateUserAsync(admin, "member", [], Cancel);
        var member = await ApiClients.SignInAsync(factory, "member", "member-password", Cancel);
        var token = await TokenClients.CreateAsync(factory, adminId, new("Script"), Cancel);
        var program = TokenClients.Bearer(factory, token.Secret);

        using var byMember = await member.GetAsync($"{V1}/mail", Cancel);
        using var statusByToken = await program.GetAsync($"{V1}/mail", Cancel);
        using var passwordByToken = await program.PutAsJsonAsync(
            $"{V1}/mail/password",
            new MailPasswordInput("stolen"),
            Cancel
        );

        Assert.AreEqual(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, statusByToken.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, passwordByToken.StatusCode);
        StringAssert.Contains(await passwordByToken.Content.ReadAsStringAsync(Cancel), SessionOnlyRoutes.Type);
        Assert.IsNull(factory.Services.GetRequiredService<MailPassword>().Get());
    }

    private WebApplicationFactory<Program> FolderFactory() => ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Folder";
            settings["Sfe:Mail:Folder"] = _mailFolder;
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
        });

    private async Task<MailStatusView> StatusAsync(HttpClient client) =>
        await TokenClients.GetAsync<MailStatusView>(client, $"{V1}/mail", Cancel);

    private async Task<MailTestView> TestAsync(HttpClient client, string to)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/mail/test", new MailTestInput(to), Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<MailTestView>(TokenClients.Json, Cancel))!;
    }
}
