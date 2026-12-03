using System.Net;
using System.Net.Sockets;
using MailKit.Security;
using MimeKit;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// <see cref="SmtpMailSender"/> against an SMTP server in the test (<see cref="FakeSmtpServer"/>): the sign-in, the
/// message, and the failures told apart (permanent or worth another try).
/// </summary>
[TestClass]
public sealed class SmtpMailSenderTests
{
    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _folder = Path.Combine(Path.GetTempPath(), "sfe-smtp-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task ItSignsInWithTheTypedPasswordAndSendsTheMessage()
    {
        await using var smtp = new FakeSmtpServer();
        var options = OptionsOf(smtp.Port);

        await Sender(typed: "typed-secret").SendAsync(MessageOf(options), options, Cancel);

        Assert.AreEqual(("sfe@example.com", "typed-secret"), smtp.SignedInAs);
        Assert.Contains("RCPT TO:<ann@example.com>", smtp.Commands);
        var text = smtp.Messages.Single();
        StringAssert.Contains(text, "Subject: Your code");
        StringAssert.Contains(text, "Code: 123456");
    }

    [TestMethod]
    public async Task TheConfiguredPasswordWinsOverTheTypedOne()
    {
        await using var smtp = new FakeSmtpServer();
        var options = OptionsOf(smtp.Port);
        options.Password = "configured-secret";

        await Sender(typed: "typed-secret").SendAsync(MessageOf(options), options, Cancel);

        Assert.AreEqual(("sfe@example.com", "configured-secret"), smtp.SignedInAs);
    }

    [TestMethod]
    public async Task WithoutAUserNameItDoesNotSignIn()
    {
        await using var smtp = new FakeSmtpServer();
        var options = OptionsOf(smtp.Port);
        options.UserName = null;

        await Sender().SendAsync(MessageOf(options), options, Cancel);

        Assert.IsFalse(smtp.Commands.Any(c => c.StartsWith("AUTH", StringComparison.Ordinal)));
        Assert.HasCount(1, smtp.Messages);
    }

    [TestMethod]
    public async Task ARefusedSignInIsPermanent()
    {
        await using var smtp = new FakeSmtpServer { AuthReply = "535 5.7.8 Authentication credentials invalid" };
        var options = OptionsOf(smtp.Port);

        var failure = await SendFailingAsync(options);

        Assert.IsTrue(failure.Permanent);
        StringAssert.Contains(failure.Message, "refused the user name or password");
        Assert.IsEmpty(smtp.Messages);
    }

    [TestMethod]
    [DataRow("550 5.1.1 No such user", true)]
    [DataRow("451 4.3.0 Try again later", false)]
    public async Task ARefusalIsPermanentAndATryLaterIsNot(string answer, bool permanent)
    {
        await using var smtp = new FakeSmtpServer { RecipientReply = answer };
        var options = OptionsOf(smtp.Port);

        var failure = await SendFailingAsync(options);

        Assert.AreEqual(permanent, failure.Permanent, failure.Message);
        StringAssert.Contains(failure.Message, answer[..3]);
        StringAssert.Contains(failure.Message, answer[10..]);
    }

    [TestMethod]
    public async Task AServerNotListeningIsTriedAgain()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var failure = await SendFailingAsync(OptionsOf(port));

        Assert.IsFalse(failure.Permanent, failure.Message);
        StringAssert.Contains(failure.Message, $"127.0.0.1:{port}");
    }

    [TestMethod]
    public async Task WithoutStartTlsNothingIsSentInClear()
    {
        await using var smtp = new FakeSmtpServer();
        var options = OptionsOf(smtp.Port);
        options.Security = MailSecurity.Auto;

        var failure = await SendFailingAsync(options);

        Assert.IsTrue(failure.Permanent, failure.Message);
        Assert.IsNull(smtp.SignedInAs);
        Assert.IsEmpty(smtp.Messages);
    }

    [TestMethod]
    [DataRow(MailSecurity.Auto, 587, SecureSocketOptions.StartTls)]
    [DataRow(MailSecurity.Auto, 25, SecureSocketOptions.StartTls)]
    [DataRow(MailSecurity.Auto, 465, SecureSocketOptions.SslOnConnect)]
    [DataRow(MailSecurity.StartTls, 465, SecureSocketOptions.StartTls)]
    [DataRow(MailSecurity.Tls, 587, SecureSocketOptions.SslOnConnect)]
    [DataRow(MailSecurity.None, 465, SecureSocketOptions.None)]
    public void TheEncryptionFollowsTheSettingThenThePort(
        MailSecurity security,
        int port,
        SecureSocketOptions expected
    ) => Assert.AreEqual(expected, SmtpMailSender.SocketOptions(new MailOptions { Security = security, Port = port }));

    private async Task<MailSendException> SendFailingAsync(MailOptions options) =>
        await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            Sender(typed: "typed-secret").SendAsync(MessageOf(options), options, Cancel)
        );

    private SmtpMailSender Sender(string? typed = null)
    {
        var password = new MailPassword(Path.Combine(_folder, "smtp-password.txt"), new MarkedProtector());
        if (typed is not null)
            password.Set(typed);
        return new SmtpMailSender(password);
    }

    private static MailOptions OptionsOf(int port) =>
        new()
        {
            Transport = MailTransport.Smtp,
            Host = "127.0.0.1",
            Port = port,
            Security = MailSecurity.None,
            UserName = "sfe@example.com",
            FromAddress = "sfe@example.com",
        };

    private static MimeMessage MessageOf(MailOptions options) =>
        MailMessages.Build(
            new OutgoingMail("ann@example.com", "Ann", "Your code", "Code: 123456"),
            options,
            DateTimeOffset.UnixEpoch
        );

    /// <summary>Protection the test can see through: enough to tell the stored text from the password.</summary>
    internal sealed class MarkedProtector : IMailPasswordProtector
    {
        public string Protect(string password) => "protected:" + Convert.ToBase64String(Text(password));

        public string? Unprotect(string protectedPassword) =>
            protectedPassword.StartsWith("protected:", StringComparison.Ordinal)
                ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protectedPassword[10..]))
                : null;

        private static byte[] Text(string text) => System.Text.Encoding.UTF8.GetBytes(text);
    }
}
