using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.EmailAddresses;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// <see cref="MailResets"/> (plan 3.1): a code mailed to a confirmed address sets a new password once, unlocks the
/// account and renews its stamp; a password changed meanwhile voids it; only enabled local accounts with a confirmed
/// address get one, as <c>Sfe:Mail:ResetFor</c> allows.
/// </summary>
[TestClass]
public sealed partial class MailResetsTests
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
        _mailFolder = Path.Combine(Path.GetTempPath(), "sfe-mail-resets-" + Guid.NewGuid().ToString("N"));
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
    public async Task TheCodeMailedSetsANewPasswordOnceUnlocksAndRenewsTheStamp()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await CreateAsync(admin, "ann", "ann@example.com");
        var resets = factory.Services.GetRequiredService<MailResets>();
        var stamp = await StampAsync(factory, ann.Id);
        await LockAsync(factory, ann.Id);

        Assert.IsTrue(await resets.RequestAsync(" ann ", Cancel));
        Assert.IsTrue(await resets.RequestAsync("ann", Cancel));
        var mails = await MailsAsync(2);
        var code = CodeIn(mails[0]);
        var wrong = await resets.CompleteAsync("ann", "AAAA-AAAA-AAAA-AAAA", NewPassword, Cancel);
        var weak = await resets.CompleteAsync("ann", code, "short", Cancel);
        var done = await resets.CompleteAsync("ann", code, NewPassword, Cancel);
        var again = await resets.CompleteAsync("ann", code, "another-password-3", Cancel);

        Assert.AreEqual(code, CodeIn(mails[1]), "asked again, the same code is mailed again");
        Assert.AreEqual(("ann@example.com", AccountEmailNotices.ResetSubject), (To(mails[0]), mails[0].Subject));
        Assert.AreEqual(
            (AccessStatus.Invalid, AccessStatus.Invalid, AccessStatus.Ok, AccessStatus.Invalid),
            (wrong.Status, weak.Status, done.Status, again.Status)
        );
        Assert.IsFalse(done.Value!.LockedOut);
        Assert.AreNotEqual(stamp, await StampAsync(factory, ann.Id));
        await ApiClients.SignInAsync(factory, "ann", NewPassword, Cancel);
    }

    [TestMethod]
    public async Task APasswordChangedMeanwhileVoidsTheCode()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var ann = await CreateAsync(admin, "ann", "ann@example.com");
        var resets = factory.Services.GetRequiredService<MailResets>();

        await resets.RequestAsync("ann", Cancel);
        var code = CodeIn((await MailsAsync(1))[0]);
        using var changed = await admin.PutAsJsonAsync(
            $"{V1}/access/users/{ann.Id}",
            new UserInput("ann", Password: "changed-by-admin-4"),
            TokenClients.Json,
            Cancel
        );
        var refused = await resets.CompleteAsync("ann", code, NewPassword, Cancel);

        Assert.AreEqual(HttpStatusCode.OK, changed.StatusCode);
        Assert.AreEqual(AccessStatus.Invalid, refused.Status);
    }

    [TestMethod]
    public async Task OnlyEnabledLocalAccountsWithAConfirmedAddressGetACode()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await CreateAsync(admin, "none", null);
        var disabled = await CreateAsync(admin, "off", "off@example.com");
        var directory = await CreateAsync(admin, "dir", "dir@example.com");
        var unconfirmed = await CreateAsync(admin, "new", "new@example.com");
        await CreateAsync(admin, "ann", "ann@example.com");
        await UpdateUsersAsync(factory, disabled.Id, u => u.Disabled = true);
        await UpdateUsersAsync(factory, directory.Id, u => u.Source = "ldap");
        await UpdateUsersAsync(factory, unconfirmed.Id, u => u.EmailConfirmed = null);
        var resets = factory.Services.GetRequiredService<MailResets>();

        foreach (var name in new[] { "nobody-at-all", "none", "off", "dir", "new", "", null })
            Assert.IsFalse(await resets.RequestAsync(name, Cancel), name);
        Assert.IsTrue(await resets.RequestAsync("ann", Cancel));
        Assert.IsTrue(resets.IsOn);
    }

    [TestMethod]
    [DataRow("Users", false, true)]
    [DataRow("Nobody", false, false)]
    [DataRow("Everyone", true, true)]
    public async Task ResetForChoosesTheAccounts(string resetFor, bool administrator, bool user)
    {
        await using var factory = MailFactory(resetFor);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        var boss = await CreateAsync(admin, "boss", "boss@example.com", isServerAdmin: true);
        await CreateAsync(admin, "ann", "ann@example.com");
        var resets = factory.Services.GetRequiredService<MailResets>();

        Assert.AreEqual(administrator, await resets.RequestAsync(boss.UserName, Cancel));
        Assert.AreEqual(user, await resets.RequestAsync("ann", Cancel));
        Assert.AreEqual(resetFor != "Nobody", resets.IsOn);
    }

    [TestMethod]
    public async Task NothingIsMailedWhenTheServerSendsNoMail()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await CreateAsync(admin, "ann", "ann@example.com");
        var resets = factory.Services.GetRequiredService<MailResets>();

        Assert.IsFalse(resets.IsOn);
        Assert.IsFalse(await resets.RequestAsync("ann", Cancel));
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("https://files.example.com/sfe/", "https://files.example.com/sfe/reset#u=ann%20b&c=")]
    [DataRow("https://files.example.com", "https://files.example.com/reset#u=ann%20b&c=")]
    public async Task TheMessageLinksToTheResetPageOnlyAtThePublicAddress(string? publicAddress, string? link)
    {
        await using var factory = MailFactory(publicAddress: publicAddress);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await CreateAsync(admin, "ann b", "ann@example.com");

        await factory.Services.GetRequiredService<MailResets>().RequestAsync("ann b", Cancel);
        var text = (await MailsAsync(1))[0].TextBody ?? "";

        if (link is null)
            Assert.IsFalse(text.Contains("reset#", StringComparison.Ordinal), text);
        else
            StringAssert.Contains(text, link + CodeIn((await MailsAsync(1))[0]));
    }

    /// <summary>
    /// <c>publicAddress</c> is the whole server's (plan 5.0: <c>Sfe:PublicAddress</c>, not a mail setting): saved from
    /// the web by server administrators, checked, trimmed, and read by the next message.
    /// </summary>
    [TestMethod]
    public async Task ThePublicAddressIsAServerSettingSavedFromTheWeb()
    {
        await using var factory = MailFactory();
        var admin = await ApiClients.SetUpAsync(factory, Cancel);
        await CreateAsync(admin, "ann", "ann@example.com");

        using var wrong = await PatchServerAsync(admin, "files.example.com");
        using var saved = await PatchServerAsync(admin, " https://files.example.com/ ");
        await factory.Services.GetRequiredService<MailResets>().RequestAsync("ann", Cancel);
        var text = (await MailsAsync(1))[0].TextBody ?? "";

        var definition = SettingCatalog.Find("publicAddress")!;
        Assert.AreEqual((SettingLevel.Server, Rights.ServerSettings), (definition.Scope, definition.Right));
        Assert.IsNull(SettingCatalog.Find("mail.publicAddress"));
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        StringAssert.Contains(await wrong.Content.ReadAsStringAsync(Cancel), "publicAddress");
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        StringAssert.Contains(text, "https://files.example.com/reset#u=ann&c=");
    }

    [TestMethod]
    [DataRow("https://files.example.com/", true)]
    [DataRow("http://192.168.1.2:5000/sfe", true)]
    [DataRow("files.example.com", false)]
    [DataRow("https://files.example.com/?x=1", false)]
    [DataRow("https://user@files.example.com/", false)]
    [DataRow("ftp://files.example.com/", false)]
    public void APublicAddressIsAnHttpAddressWithNothingAfterThePath(string address, bool valid) =>
        Assert.AreEqual(valid, PublicAddresses.IsAddress(address));

    private Task<HttpResponseMessage> PatchServerAsync(HttpClient admin, string publicAddress) =>
        admin.PatchAsJsonAsync(
            $"{V1}/settings?level=server",
            new SettingChanges(new Dictionary<string, JsonNode?> { ["publicAddress"] = publicAddress }, null, null),
            Cancel
        );

    private async Task<UserInfo> CreateAsync(HttpClient admin, string name, string? email, bool isServerAdmin = false)
    {
        using var response = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput(name, Password: AnnPassword + "-" + name, IsServerAdmin: isServerAdmin, Email: email),
            TokenClients.Json,
            Cancel
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<UserInfo>(TokenClients.Json, Cancel))!;
    }

    private async Task UpdateUsersAsync(WebApplicationFactory<Program> factory, int id, Action<UserAccount> change)
    {
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(Cancel);
        change(await db.Users.SingleAsync(u => u.Id == id, Cancel));
        await db.SaveChangesAsync(Cancel);
    }

    private Task LockAsync(WebApplicationFactory<Program> factory, int id) =>
        UpdateUsersAsync(factory, id, u => u.LockedUntil = DateTime.UtcNow.AddHours(1));

    private async Task<string> StampAsync(WebApplicationFactory<Program> factory, int id)
    {
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(Cancel);
        return (await db.Users.SingleAsync(u => u.Id == id, Cancel)).SecurityStamp;
    }

    private static string To(MimeMessage message) => message.To.Mailboxes.Single().Address;

    private static string CodeIn(MimeMessage message) => CodePattern().Match(message.TextBody ?? "").Value;

    [GeneratedRegex("[A-Z2-9]{4}(-[A-Z2-9]{4}){3}")]
    private static partial Regex CodePattern();

    private WebApplicationFactory<Program> MailFactory(string resetFor = "Everyone", string? publicAddress = null) =>
        ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Transport"] = "Folder";
            settings["Sfe:Mail:Folder"] = _mailFolder;
            settings["Sfe:Mail:FromAddress"] = "sfe@example.com";
            settings["Sfe:Mail:ResetFor"] = resetFor;
            settings["Sfe:PublicAddress"] = publicAddress;
        });

    /// <summary>The messages of the mail folder, oldest first, once there are <paramref name="count"/>.</summary>
    private async Task<IReadOnlyList<MimeMessage>> MailsAsync(int count)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        string[] files;
        while ((files = Files()).Length < count && DateTime.UtcNow < until)
            await Task.Delay(50, Cancel);
        Assert.HasCount(count, files);
        var messages = new List<MimeMessage>();
        foreach (var file in files.OrderBy(File.GetLastWriteTimeUtc))
            messages.Add(await MailFiles.LoadAsync(file, Cancel));
        return messages;

        string[] Files() => Directory.Exists(_mailFolder) ? Directory.GetFiles(_mailFolder, "*.eml") : [];
    }
}
