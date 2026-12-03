using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Tests.Mailing;

/// <summary>
/// <see cref="SmtpMailSender"/> against real SMTP servers: three Mailpit containers started by
/// <c>agents/tools/mail-check/run.sh</c> (STARTTLS required on 2525, TLS from the start on 2465, plain on 2526, each
/// signing in <c>ann</c>, their messages read back from their API on 8025–8027). Inconclusive unless
/// <c>SFE_TEST_MAIL_CERT</c> names the servers' self-signed certificate, which these tests pin in place of the
/// system's authorities (<see cref="SmtpMailSender.CertificateCheck"/>): never in CI.
/// </summary>
[TestClass]
[TestCategory("LiveMail")]
[DoNotParallelize]
public sealed class MailLiveTests
{
    private const string UserName = "ann";
    private const string Password = "pass-word-1";

    private static readonly string? CertificatePath = Environment.GetEnvironmentVariable("SFE_TEST_MAIL_CERT");

    private static readonly (int Smtp, int Api) StartTls = (2525, 8025);
    private static readonly (int Smtp, int Api) Tls = (2465, 8026);
    private static readonly (int Smtp, int Api) Plain = (2526, 8027);

    private readonly HttpClient _mailpit = new();
    private X509Certificate2 _pinned = null!;
    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancel => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(CertificatePath))
            Assert.Inconclusive("Set SFE_TEST_MAIL_CERT (agents/tools/mail-check/run.sh) to run these.");
        _pinned = X509CertificateLoader.LoadCertificateFromFile(CertificatePath);
        _folder = Path.Combine(Path.GetTempPath(), "sfe-mail-live-" + Guid.NewGuid().ToString("N"));
        foreach (var server in new[] { StartTls, Tls, Plain })
            await _mailpit.DeleteAsync($"http://localhost:{server.Api}/api/v1/messages", Cancel);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _mailpit.Dispose();
        _pinned?.Dispose();
        if (_folder is not null && Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task StartTlsThenTheSignInDeliversTheMessage()
    {
        var subject = await SendAsync(StartTls.Smtp, MailSecurity.Auto);

        Assert.AreEqual("ann@example.com", await DeliveredToAsync(StartTls.Api, subject));
    }

    [TestMethod]
    public async Task TlsFromTheStartDeliversTheMessage()
    {
        var subject = await SendAsync(Tls.Smtp, MailSecurity.Tls);

        Assert.AreEqual("ann@example.com", await DeliveredToAsync(Tls.Api, subject));
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefusedForGood()
    {
        var failure = await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            SendAsync(StartTls.Smtp, MailSecurity.Auto, password: "wrong")
        );

        Assert.IsTrue(failure.Permanent, failure.Message);
        StringAssert.Contains(failure.Message, "refused the user name or password");
    }

    [TestMethod]
    public async Task ACertificateNoAuthorityVouchesForIsRefused()
    {
        var failure = await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            SendAsync(StartTls.Smtp, MailSecurity.Auto, pinned: false)
        );

        Assert.IsTrue(failure.Permanent, failure.Message);
        StringAssert.Contains(failure.Message, "No encrypted connection");
    }

    [TestMethod]
    public async Task AServerWithoutEncryptionIsRefusedUnlessNoneIsChosen()
    {
        var refused = await Assert.ThrowsExactlyAsync<MailSendException>(() =>
            SendAsync(Plain.Smtp, MailSecurity.Auto)
        );
        var subject = await SendAsync(Plain.Smtp, MailSecurity.None);

        Assert.IsTrue(refused.Permanent, refused.Message);
        Assert.AreEqual(1, await CountAsync(Plain.Api), "only the message sent with None");
        Assert.AreEqual("ann@example.com", await DeliveredToAsync(Plain.Api, subject));
    }

    /// <summary>Sends a message of a subject of its own through the server on <paramref name="port"/>.</summary>
    private async Task<string> SendAsync(
        int port,
        MailSecurity security,
        string password = Password,
        bool pinned = true
    )
    {
        var options = new MailOptions
        {
            Transport = MailTransport.Smtp,
            Host = "localhost",
            Port = port,
            Security = security,
            UserName = UserName,
            Password = password,
            FromAddress = "sfe@example.com",
        };
        var subject = $"SFE live check {Guid.NewGuid():N}";
        var sender = new SmtpMailSender(new MailPassword(Path.Combine(_folder, "p.txt"), new NoProtector()))
        {
            CertificateCheck = pinned ? Pinned : null,
        };
        using var message = MailMessages.Build(
            new OutgoingMail("ann@example.com", "Ann", subject, "Code: 123456"),
            options,
            DateTimeOffset.UtcNow
        );
        await sender.SendAsync(message, options, Cancel);
        return subject;
    }

    /// <summary>
    /// The servers' own certificate, for its name, and nothing else: as an authority would vouch for it.
    /// </summary>
    private bool Pinned(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors) =>
        certificate is not null
        && (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None
        && certificate.GetCertHashString(HashAlgorithmName.SHA256)
            == _pinned.GetCertHashString(HashAlgorithmName.SHA256);

    /// <summary>The recipient of the message of <paramref name="subject"/> once Mailpit has it (5 s at most).</summary>
    private async Task<string?> DeliveredToAsync(int api, string subject)
    {
        for (var i = 0; i < 50; i++)
        {
            var found = (await MessagesAsync(api)).FirstOrDefault(m => m!["Subject"]?.GetValue<string>() == subject);
            if (found is not null)
                return found["To"]![0]!["Address"]!.GetValue<string>();
            await Task.Delay(100, Cancel);
        }
        return null;
    }

    private async Task<int> CountAsync(int api) => (await MessagesAsync(api)).Count;

    private async Task<JsonArray> MessagesAsync(int api) =>
        (await _mailpit.GetFromJsonAsync<JsonObject>($"http://localhost:{api}/api/v1/messages", Cancel))![
            "messages"
        ]!.AsArray();

    private sealed class NoProtector : IMailPasswordProtector
    {
        public string Protect(string password) => password;

        public string? Unprotect(string protectedPassword) => protectedPassword;
    }
}
