using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using MimeKit;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// My account › E-mail (plan 2.3, <c>me/email</c>): an address given with the password waits apart until the code
/// mailed to it comes back, then replaces the account's and the old one is told; removed with the password; refused
/// when no mail can go.
/// </summary>
[TestClass]
public sealed partial class OwnEmailRouteTests
{
    private const string AnnPassword = "ann-password-1";

    private TestLibrary _library = null!;
    private string _mailFolder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-own-email-" + Guid.NewGuid().ToString("N"));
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
    public async Task ANewAddressWaitsForItsCodeThenReplacesTheOldOneWhichIsTold()
    {
        await using var factory = MailFactory();
        var ann = await AnnAsync(factory, "ann@example.com");

        var waiting = await PostAsync<OwnEmailStatus>(ann, "", new OwnEmailInput("ann@example.org", AnnPassword));
        var code = CodeIn((await MailsAsync(1)).Single(), "ann@example.org");
        using var wrong = await ann.PostAsJsonAsync($"{V1}/me/email/confirm", new OwnEmailCode("AAAA-AAAA"), Cancel);
        var confirmed = await PostAsync<OwnEmailStatus>(ann, "/confirm", new OwnEmailCode(code));
        var notice = (await MailsAsync(2)).Single(m => m.Subject == AccountEmailNotices.ChangedSubject);

        Assert.AreEqual(("ann@example.com", "ann@example.org"), (waiting.Email, waiting.Pending));
        Assert.IsTrue(waiting.CanSet && waiting.MailOn);
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Cancel), "code");
        Assert.AreEqual(("ann@example.org", (string?)null), (confirmed.Email, confirmed.Pending));
        Assert.AreEqual("ann@example.com", notice.To.Mailboxes.Single().Address);
        StringAssert.Contains(notice.TextBody, "“ann” was changed.");
    }

    [TestMethod]
    public async Task TheAddressIsRemovedWithThePasswordAndTheOldOneTold()
    {
        await using var factory = MailFactory();
        var ann = await AnnAsync(factory, "ann@example.com");

        using var wrong = await RemoveAsync(ann, "guess");
        using var removing = await RemoveAsync(ann, AnnPassword);
        var removed = (await removing.Content.ReadFromJsonAsync<OwnEmailStatus>(TokenClients.Json, Cancel))!;
        var notice = (await MailsAsync(1)).Single();

        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Cancel), "password");
        Assert.AreEqual(HttpStatusCode.OK, removing.StatusCode, await removing.Content.ReadAsStringAsync(Cancel));
        Assert.IsNull(removed.Email);
        StringAssert.Contains(notice.TextBody, "“ann” was removed.");
    }

    [TestMethod]
    public async Task NoCodeGoesWithoutThePasswordTwiceInAMinuteOrToTheSameAddress()
    {
        await using var factory = MailFactory();
        var ann = await AnnAsync(factory, "ann@example.com");

        using var noPassword = await BeginAsync(ann, new OwnEmailInput("ann@example.org", "guess"));
        using var same = await BeginAsync(ann, new OwnEmailInput("ANN@example.com", AnnPassword));
        using var first = await BeginAsync(ann, new OwnEmailInput("ann@example.org", AnnPassword));
        using var second = await BeginAsync(ann, new OwnEmailInput("ann@example.net", AnnPassword));

        Assert.AreEqual(
            (HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.OK, HttpStatusCode.Conflict),
            (noPassword.StatusCode, same.StatusCode, first.StatusCode, second.StatusCode)
        );
        Assert.HasCount(1, await MailsAsync(1));
    }

    [TestMethod]
    public async Task NothingIsAskedWhenTheServerSendsNoMail()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var ann = await AnnAsync(factory, null);

        var status = await TokenClients.GetAsync<OwnEmailStatus>(ann, $"{V1}/me/email", Cancel);
        using var refused = await BeginAsync(ann, new OwnEmailInput("ann@example.org", AnnPassword));

        Assert.AreEqual(new OwnEmailStatus(null, null, null, true, false), status);
        Assert.AreEqual(HttpStatusCode.Conflict, refused.StatusCode);
        StringAssert.Contains(await refused.Content.ReadAsStringAsync(Cancel), "can't send e-mail");
    }

    /// <summary>
    /// Ann, a regular account of Users with <paramref name="email"/> set by the administrator, signed in.
    /// </summary>
    private async Task<HttpClient> AnnAsync(WebApplicationFactory<Program> factory, string? email)
    {
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var groups = await TokenClients.GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Cancel);
        var users = groups.Single(g => g.BuiltIn == BuiltInGroup.Users);
        using var created = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("ann", Password: AnnPassword, GroupIds: [users.Id], Email: email),
            TokenClients.Json,
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode, await created.Content.ReadAsStringAsync(Cancel));
        return await ApiClients.SignInAsync(factory, "ann", AnnPassword, Cancel);
    }

    private async Task<HttpResponseMessage> BeginAsync(HttpClient client, OwnEmailInput input) =>
        await client.PostAsJsonAsync($"{V1}/me/email", input, Cancel);

    /// <summary><c>DELETE me/email</c>, the password in the body.</summary>
    private async Task<HttpResponseMessage> RemoveAsync(HttpClient client, string password)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"{V1}/me/email")
        {
            Content = JsonContent.Create(new OwnEmailRemoval(password)),
        };
        return await client.SendAsync(request, Cancel);
    }

    private async Task<T> PostAsync<T>(HttpClient client, string path, object input)
    {
        using var response = await client.PostAsJsonAsync($"{V1}/me/email{path}", input, Cancel);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<T>(TokenClients.Json, Cancel))!;
    }

    private static string CodeIn(MimeMessage message, string to)
    {
        Assert.AreEqual(
            (to, AccountEmailNotices.CodeSubject),
            (message.To.Mailboxes.Single().Address, message.Subject)
        );
        return CodePattern().Match(message.TextBody ?? "").Value;
    }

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
