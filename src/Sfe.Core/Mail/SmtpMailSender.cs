using System.Net.Security;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// Sends through an SMTP server with MailKit: one connection per message (a few a day), signed in when a user name is
/// set, encrypted as <see cref="MailSecurity"/> says, the certificate checked. The waits are the ones of calls to
/// providers (<see cref="OutboundPolicy"/>). Nothing of the conversation is logged: it carries the password.
/// </summary>
public sealed class SmtpMailSender(MailPassword password) : IMailSender
{
    /// <summary>How long the SMTP server may take to accept the connection (and its encryption).</summary>
    public static readonly TimeSpan ConnectTimeout = OutboundPolicy.ConnectTimeout;

    /// <summary>How long each later step may take to be answered.</summary>
    public static readonly TimeSpan AnswerTimeout = OutboundPolicy.AnswerTimeout;

    private const int ImplicitTlsPort = 465;

    /// <inheritdoc/>
    public MailTransport Transport => MailTransport.Smtp;

    /// <summary>
    /// Replaces the check of the server's certificate: for the live check only (a test server's self-signed
    /// certificate, pinned). Null, as the server runs: MailKit's check, the system's authorities and the host name.
    /// </summary>
    internal RemoteCertificateValidationCallback? CertificateCheck { get; init; }

    /// <inheritdoc/>
    public async Task SendAsync(MimeMessage message, MailOptions options, CancellationToken cancellationToken)
    {
        try
        {
            await SendOnceAsync(message, options, cancellationToken);
        }
        catch (Exception ex) when (SmtpFailures.Of(ex, options, cancellationToken) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>
    /// The MailKit choice for <paramref name="options"/> (<see cref="MailSecurity.Auto"/>: by the port).
    /// </summary>
    public static SecureSocketOptions SocketOptions(MailOptions options) =>
        options.Security switch
        {
            MailSecurity.Tls => SecureSocketOptions.SslOnConnect,
            MailSecurity.StartTls => SecureSocketOptions.StartTls,
            MailSecurity.None => SecureSocketOptions.None,
            _ => options.Port == ImplicitTlsPort ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
        };

    private async Task SendOnceAsync(MimeMessage message, MailOptions options, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient
        {
            Timeout = (int)AnswerTimeout.TotalMilliseconds,
            ServerCertificateValidationCallback = CertificateCheck,
        };
        await ConnectAsync(client, options, cancellationToken);
        if (!string.IsNullOrWhiteSpace(options.UserName))
        {
            var secret = password.Of(options) ?? string.Empty;
            await client.AuthenticateAsync(options.UserName.Trim(), secret, cancellationToken);
        }
        await client.SendAsync(new MailKit.SendRequest(message), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    private static async Task ConnectAsync(SmtpClient client, MailOptions options, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(ConnectTimeout);
        try
        {
            await client.ConnectAsync(options.Host!.Trim(), options.Port, SocketOptions(options), limit.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MailSendException(
                $"The SMTP server {SmtpFailures.Server(options)} did not answer within "
                    + $"{ConnectTimeout.TotalSeconds:0} seconds.",
                permanent: false,
                ex
            );
        }
    }
}
