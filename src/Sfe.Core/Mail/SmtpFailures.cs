using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// What went wrong talking to the SMTP server, as an administrator reads it (the server's own answer when it gave one),
/// and whether trying again may help.
/// </summary>
public static class SmtpFailures
{
    /// <summary>
    /// <paramref name="ex"/> as a <see cref="MailSendException"/>; null for a cancellation by the caller and for what is
    /// not a failure of the mail (a bug, left to propagate).
    /// </summary>
    public static MailSendException? Of(Exception ex, MailOptions options, CancellationToken cancellationToken)
    {
        var server = Server(options);
        return ex switch
        {
            MailSendException failure => failure,
            OperationCanceledException when cancellationToken.IsCancellationRequested => null,
            MailKit.Security.AuthenticationException => Permanent(
                $"The SMTP server {server} refused the user name or password: {ex.Message}",
                ex
            ),
            SmtpCommandException command => Command(command, server),
            SslHandshakeException => Permanent($"No encrypted connection with {server}: {FirstLine(ex)}", ex),
            // STARTTLS or the sign-in asked for, and the server doesn't offer it.
            NotSupportedException => Permanent($"The SMTP server {server} can't: {ex.Message}", ex),
            SmtpProtocolException or IOException or SocketException or TimeoutException or OperationCanceledException =>
                new MailSendException($"The SMTP server {server} could not be reached: {FirstLine(ex)}", false, ex),
            _ => null,
        };
    }

    /// <summary><c>host:port</c>, as the settings name it.</summary>
    public static string Server(MailOptions options) => $"{options.Host?.Trim()}:{options.Port}";

    /// <summary>A refusal (5xx) is permanent; "try later" (4xx) is not.</summary>
    private static MailSendException Command(SmtpCommandException ex, string server)
    {
        var code = (int)ex.StatusCode;
        return new MailSendException($"The SMTP server {server} answered {code}: {ex.Message}", code >= 500, ex);
    }

    private static MailSendException Permanent(string message, Exception ex) => new(message, permanent: true, ex);

    /// <summary>MailKit's handshake messages go on for lines of advice: the first says what happened.</summary>
    private static string FirstLine(Exception ex) => ex.Message.Split('\n', 2)[0].Trim();
}
