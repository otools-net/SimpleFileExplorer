using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.TwoStep;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>
/// <c>POST session/password-reset[/complete]</c> (plan 3.2): the same answer for every name, one mail a minute per
/// account, a reset that ends the account's sessions, tells its address and still asks for its second step, and no
/// code in the log.
/// </summary>
[TestClass]
public sealed partial class PasswordResetRouteTests
{
    private const string AnnPassword = "ann-password-1";
    private const string NewPassword = "a-new-password-2";

    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-reset-routes-" + Guid.NewGuid().ToString("N"));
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
    public async Task EveryNameGetsTheSameAnswerAndOnlyTheAccountAMailOnceAMinute()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await AnnAsync(admin);
        using var visitor = ApiClients.Create(factory);

        var answers = new List<(HttpStatusCode, string)>();
        foreach (var name in new[] { "ann", "nobody-at-all", ApiClients.AdminName, "", "ann" })
        {
            using var response = await visitor.PostAsJsonAsync(
                $"{V1}/session/password-reset",
                new PasswordResetRequest(name),
                Cancel
            );
            answers.Add((response.StatusCode, await response.Content.ReadAsStringAsync(Cancel)));
        }
        await Task.Delay(500, Cancel);

        Assert.HasCount(1, answers.Distinct(), string.Join(" | ", answers));
        Assert.AreEqual(HttpStatusCode.OK, answers[0].Item1);
        Assert.AreEqual("ann@example.com", To((await MailsAsync(1)).Single()), "the second ask came too soon");
    }

    [TestMethod]
    public async Task AResetEndsTheSessionsTellsTheAddressAndStillAsksForTheSecondStep()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await AnnAsync(admin);
        var ann = await ApiClients.SignInAsync(factory, "ann", AnnPassword, Cancel);
        await TurnOnSecondStepAsync(ann);
        using var visitor = ApiClients.Create(factory);

        (await AskAsync(visitor, "ann")).Dispose();
        var code = CodeIn((await MailsAsync(1)).Single());
        using var wrong = await CompleteAsync(visitor, new("ann", "AAAA-AAAA-AAAA-AAAA", NewPassword));
        using var done = await CompleteAsync(visitor, new("ann", code, NewPassword));
        using var again = await CompleteAsync(visitor, new("ann", code, "another-password-3"));
        using var oldSession = await ann.GetAsync($"{V1}/me/email", Cancel);
        using var signIn = await visitor.PostAsJsonAsync(
            $"{V1}/session/login",
            new SignInRequest("ann", NewPassword),
            Cancel
        );
        var notice = (await MailsAsync(2)).Single(m => m.Subject == AccountEmailNotices.PasswordChangedSubject);

        Assert.AreEqual(
            (HttpStatusCode.BadRequest, HttpStatusCode.NoContent, HttpStatusCode.BadRequest),
            (wrong.StatusCode, done.StatusCode, again.StatusCode)
        );
        Assert.AreEqual(HttpStatusCode.Unauthorized, oldSession.StatusCode, "ann's session ended");
        var answer = await signIn.Content.ReadFromJsonAsync<SessionInfo>(TokenClients.Json, Cancel);
        Assert.IsNotNull(answer!.SecondStep, "the second step is still asked");
        Assert.IsNull(answer.User);
        Assert.AreEqual("ann@example.com", To(notice));
    }

    [TestMethod]
    public async Task TheSignInPageIsToldWhenResetsByMailAreOffered()
    {
        await using var off = ApiClients.CreateFactory(_library);
        await ApiClients.SetUpAsync(off, Cancel);
        var withoutMail = await TokenClients.GetAsync<SessionInfo>(ApiClients.Create(off), $"{V1}/session", Cancel);
        await off.DisposeAsync();
        await using var on = MailFactory();
        var withMail = await TokenClients.GetAsync<SessionInfo>(ApiClients.Create(on), $"{V1}/session", Cancel);

        Assert.AreEqual((false, true), (withoutMail.PasswordResetByMail, withMail.PasswordResetByMail));
    }

    [TestMethod]
    public async Task TheCodeIsNeverWrittenToTheLog()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await AnnAsync(admin);
        using var visitor = ApiClients.Create(factory);

        (await AskAsync(visitor, "ann")).Dispose();
        var code = CodeIn((await MailsAsync(1)).Single());
        (await CompleteAsync(visitor, new("ann", code, NewPassword))).Dispose();
        await factory.Services.GetRequiredService<AuditLogService>().FlushAsync(cancellationToken: Cancel);

        var lines = await admin.GetStringAsync($"{V1}/logs?q=Password+reset", Cancel);
        var withCode = JsonNode.Parse(await admin.GetStringAsync($"{V1}/logs?q={code}", Cancel))!;
        StringAssert.Contains(lines, "a code was mailed");
        StringAssert.Contains(lines, "has a new password");
        Assert.IsEmpty(withCode["entries"]!.AsArray());
    }

    private async Task AnnAsync(HttpClient admin)
    {
        var groups = await TokenClients.GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Cancel);
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        using var created = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("ann", Password: AnnPassword, GroupIds: [users.Id], Email: "ann@example.com"),
            TokenClients.Json,
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode, await created.Content.ReadAsStringAsync(Cancel));
    }

    private async Task TurnOnSecondStepAsync(HttpClient client)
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
        Assert.AreEqual(HttpStatusCode.OK, confirmed.StatusCode);
    }

    private Task<HttpResponseMessage> AskAsync(HttpClient client, string name) =>
        client.PostAsJsonAsync($"{V1}/session/password-reset", new PasswordResetRequest(name), Cancel);

    private Task<HttpResponseMessage> CompleteAsync(HttpClient client, PasswordResetCompletion input) =>
        client.PostAsJsonAsync($"{V1}/session/password-reset/complete", input, Cancel);

    private static string To(MimeMessage message) => message.To.Mailboxes.Single().Address;

    private static string CodeIn(MimeMessage message) => CodePattern().Match(message.TextBody ?? "").Value;

    [GeneratedRegex("[A-Z2-9]{4}(-[A-Z2-9]{4}){3}")]
    private static partial Regex CodePattern();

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
}
