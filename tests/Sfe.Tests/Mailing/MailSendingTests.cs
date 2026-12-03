using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Api.Security.ProtectedSecrets;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// The message built from an <see cref="OutgoingMail"/>, the folder transport's files, the transport picked by
/// <see cref="MailSending"/>, and the SMTP password kept protected (<see cref="MailPassword"/>).
/// </summary>
[TestClass]
public sealed class MailSendingTests
{
    private string _root = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _root = Path.Combine(Path.GetTempPath(), "sfe-mail-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    public async Task TheFolderTransportWritesOneWholeMessagePerMail()
    {
        var sending = Sending(FolderOptions());

        await sending.SendAsync(Mail("Your code", "Code: 123456", "<p>Code: <b>123456</b></p>"), Cancel);
        await sending.SendAsync(Mail("Second", "Two"), Cancel);

        var folder = Path.Combine(_root, "mail-out");
        var files = Directory.GetFiles(folder).Order().ToArray();
        Assert.HasCount(2, files, string.Join(", ", files));
        Assert.IsTrue(files.All(f => f.EndsWith(FolderMailSender.Extension, StringComparison.Ordinal)));
        using var message = await MailFiles.LoadAsync(
            files.Single(f => File.ReadAllText(f).Contains("Your code")),
            Cancel
        );
        Assert.AreEqual("\"SFE\" <sfe@example.com>", message.From.ToString());
        Assert.AreEqual("\"Ann\" <ann@example.com>", message.To.ToString());
        Assert.AreEqual("Code: 123456", message.TextBody?.Trim());
        Assert.AreEqual("<p>Code: <b>123456</b></p>", message.HtmlBody?.Trim());
        Assert.AreEqual("auto-generated", message.Headers["Auto-Submitted"]);
        Assert.EndsWith("@example.com", message.MessageId);
        if (!OperatingSystem.IsWindows())
        {
            Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(files[0]));
        }
    }

    [TestMethod]
    public async Task NothingIsSentWhileMailIsOffOrIncomplete()
    {
        var off = await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            Sending(new MailOptions()).SendAsync(Mail("Off", "Off"), Cancel)
        );
        var noHost = await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            Sending(new MailOptions { Transport = MailTransport.Smtp, FromAddress = "sfe@example.com" })
                .SendAsync(Mail("No host", "No host"), Cancel)
        );

        Assert.IsTrue(off.Permanent && noHost.Permanent);
        StringAssert.Contains(off.Message, "off");
        StringAssert.Contains(noHost.Message, "No SMTP server");
        Assert.IsFalse(Directory.Exists(Path.Combine(_root, "mail-out")));
    }

    [TestMethod]
    public void ItIsOnOnceATransportAndItsSettingsAreComplete()
    {
        Assert.IsFalse(Sending(new MailOptions()).IsOn);
        Assert.IsFalse(Sending(new MailOptions { Transport = MailTransport.Folder }).IsOn);
        Assert.IsFalse(Sending(new MailOptions { Transport = MailTransport.Smtp, FromAddress = "a@b.c" }).IsOn);
        Assert.IsTrue(
            Sending(
                new MailOptions
                {
                    Transport = MailTransport.Smtp,
                    FromAddress = "a@b.c",
                    Host = "h",
                }
            ).IsOn
        );
        Assert.IsTrue(Sending(FolderOptions()).IsOn);
    }

    [TestMethod]
    public void ThePasswordIsKeptProtectedAndReadBackWithTheSameKeysOnly()
    {
        var keys = new EphemeralDataProtectionProvider();
        var path = Path.Combine(_root, "mail", "smtp-password.txt");
        new MailPassword(path, new MailPasswordProtection(keys)).Set("smtp-secret");

        Assert.DoesNotContain("smtp-secret", File.ReadAllText(path));
        Assert.AreEqual("smtp-secret", new MailPassword(path, new MailPasswordProtection(keys)).Get());
        var otherKeys = new MailPassword(path, new MailPasswordProtection(new EphemeralDataProtectionProvider()));
        Assert.IsNull(otherKeys.Get());
    }

    [TestMethod]
    public void TheConfiguredPasswordWinsAndARemovedOneIsGone()
    {
        var password = new MailPassword(
            Path.Combine(_root, "mail", "smtp-password.txt"),
            new MailPasswordProtection(new EphemeralDataProtectionProvider())
        );
        password.Set("typed");

        Assert.AreEqual("configured", password.Of(new MailOptions { Password = "configured" }));
        Assert.AreEqual("typed", password.Of(new MailOptions()));
        password.Remove();
        Assert.IsNull(password.Of(new MailOptions()));
        Assert.IsFalse(File.Exists(password.Path));
    }

    [TestMethod]
    [DataRow("sfe@example.com", true)]
    [DataRow("  ann.b+tag@mail.example.org ", true)]
    [DataRow("Ann <ann@example.com>", false)]
    [DataRow("ann@example.com, bob@example.com", false)]
    [DataRow("ann@", false)]
    [DataRow("@example.com", false)]
    [DataRow("ann example.com", false)]
    [DataRow("ann@exa mple.com", false)]
    [DataRow("ann@example.com\r\nBcc: x@y.z", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void AnAddressIsOneBareAddress(string? text, bool valid) =>
        Assert.AreEqual(valid, MailAddresses.IsAddress(text), text);

    [TestMethod]
    public void AnAddressHasAtMost254Characters()
    {
        var local = new string('a', 64);
        var domain = string.Join('.', Enumerable.Repeat(new string('b', 60), 3)) + ".example.org";

        Assert.IsTrue(MailAddresses.IsAddress($"{local}@{domain[..(MailAddresses.MaxLength - 65)]}"));
        Assert.IsFalse(MailAddresses.IsAddress($"{local}@{domain}"));
    }

    private MailOptions FolderOptions() =>
        new()
        {
            Transport = MailTransport.Folder,
            Folder = "mail-out",
            FromAddress = "sfe@example.com",
        };

    private MailSending Sending(MailOptions options) =>
        new(() => options, [new FolderMailSender(_root)], TimeProvider.System);

    private static OutgoingMail Mail(string subject, string text, string? html = null) =>
        new("ann@example.com", "Ann", subject, text, html);
}
