using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// The <c>mail.*</c> settings: their defaults, server level for its administrators, checked one by one, what
/// <see cref="MailSending"/> reads, and the password and folder never among them.
/// </summary>
[TestClass]
public sealed class MailSettingsTests
{
    private static readonly string[] Keys =
    [
        "mail.transport",
        "mail.host",
        "mail.port",
        "mail.security",
        "mail.userName",
        "mail.fromAddress",
        "mail.fromName",
        "mail.resetFor",
    ];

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
    public void MailIsOffByDefaultAndItsSettingsAreTheServersOwn()
    {
        var options = new SfeOptions().Mail;

        Assert.AreEqual(
            (MailTransport.None, 587, MailSecurity.Auto, "SFE", "data/mail"),
            (options.Transport, options.Port, options.Security, options.FromName, options.Folder)
        );
        CollectionAssert.AreEquivalent(
            Keys,
            SettingCatalog.All.Select(d => d.Key).Where(k => k.StartsWith("mail.", StringComparison.Ordinal)).ToArray()
        );
        foreach (var key in Keys)
        {
            var definition = SettingCatalog.Find(key)!;
            Assert.AreEqual((SettingLevel.Server, Rights.ServerSettings), (definition.Scope, definition.Right), key);
        }
    }

    [TestMethod]
    public void EachValueIsCheckedAlone()
    {
        var wrong = new MailSettings
        {
            Port = 0,
            Host = "smtp example.com",
            FromAddress = "Ann <ann@example.com>",
            FromName = "SFE\r\nBcc: x@y.z",
            UserName = new string('u', MailOptions.MaxUserNameLength + 1),
        };
        // Incomplete is not wrong: SMTP without its server is what Problem() tells.
        var incomplete = new MailSettings { Transport = MailTransport.Smtp, Port = 587 };

        CollectionAssert.AreEquivalent(
            new[] { "mail.port", "mail.host", "mail.fromAddress", "mail.fromName", "mail.userName" },
            wrong.Errors().Select(e => e.Key).ToArray()
        );
        Assert.IsEmpty(incomplete.Errors());
    }

    [TestMethod]
    public async Task TheSettingsAreSavedCheckedAndReadBySending()
    {
        await using var factory = ApiClients.CreateFactory(_library);
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var wrong = await PatchAsync(
            admin,
            new() { ["mail.port"] = 70000, ["mail.fromAddress"] = "not an address" }
        );
        using var saved = await PatchAsync(
            admin,
            new()
            {
                ["mail.transport"] = "smtp",
                ["mail.host"] = " smtp.example.com ",
                ["mail.port"] = 465,
                ["mail.security"] = "tls",
                ["mail.userName"] = "sfe@example.com",
                ["mail.fromAddress"] = "sfe@example.com",
                ["mail.fromName"] = "Home files",
            }
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        var errors = await wrong.Content.ReadAsStringAsync(Cancel);
        StringAssert.Contains(errors, "mail.port");
        StringAssert.Contains(errors, "mail.fromAddress");
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        var sending = factory.Services.GetRequiredService<MailSending>();
        Assert.AreEqual(
            (MailTransport.Smtp, "smtp.example.com", 465, MailSecurity.Tls, "Home files"),
            (
                sending.Options.Transport,
                sending.Options.Host,
                sending.Options.Port,
                sending.Options.Security,
                sending.Options.FromName
            )
        );
        Assert.IsTrue(sending.IsOn);
    }

    [TestMethod]
    public async Task AnIncompleteConfigurationBlocksNoOtherSave()
    {
        await using var factory = ApiClients.CreateFactory(_library, settings =>
            settings["Sfe:Mail:Transport"] = "Smtp"
        );
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        using var saved = await PatchAsync(admin, new() { ["logs.retentionDays"] = 60 });

        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode, await saved.Content.ReadAsStringAsync(Cancel));
        var sending = factory.Services.GetRequiredService<MailSending>();
        Assert.IsFalse(sending.IsOn);
        Assert.AreEqual("No sender address is set for e-mail.", sending.Options.Problem());
    }

    [TestMethod]
    public async Task ThePasswordAndTheFolderAreNeverSettings()
    {
        await using var factory = ApiClients.CreateFactory(_library, settings =>
        {
            settings["Sfe:Mail:Password"] = "configured-smtp-secret";
            settings["Sfe:Mail:Folder"] = "configured-mail-folder";
        });
        var admin = await ApiClients.SetUpAsync(factory, Cancel);

        var view = await admin.GetStringAsync($"{V1}/settings?level=server", Cancel);
        using var change = await PatchAsync(admin, new() { ["mail.password"] = "typed", ["mail.folder"] = "/etc" });

        Assert.DoesNotContain("configured-smtp-secret", view);
        Assert.DoesNotContain("configured-mail-folder", view);
        StringAssert.Contains(view, "mail.fromAddress");
        var options = factory.Services.GetRequiredService<MailSending>().Options;
        Assert.AreEqual(("configured-smtp-secret", "configured-mail-folder"), (options.Password, options.Folder));
        Assert.AreNotEqual(HttpStatusCode.OK, change.StatusCode);
    }

    private Task<HttpResponseMessage> PatchAsync(HttpClient client, Dictionary<string, JsonNode?> values) =>
        client.PatchAsJsonAsync($"{V1}/settings?level=server", new SettingChanges(values, null, null), Cancel);
}
