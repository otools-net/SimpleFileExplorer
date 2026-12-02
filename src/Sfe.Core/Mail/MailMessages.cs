using MimeKit;
using MimeKit.Utils;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>The MIME message of an <see cref="OutgoingMail"/>, from the sender the settings name.</summary>
public static class MailMessages
{
    /// <summary>
    /// The message, plain text and HTML as alternatives when both are given. Its id names the sender's domain, never
    /// this computer's name; marked as sent by a program (RFC 3834) so that holiday replies don't answer it.
    /// </summary>
    /// <exception cref="MailSendException">No sender address is set (permanent).</exception>
    public static MimeMessage Build(OutgoingMail mail, MailOptions options, DateTimeOffset now)
    {
        if (!MailAddresses.IsAddress(options.FromAddress))
            throw new MailSendException("No sender address is set for e-mail.", permanent: true);
        var from = options.FromAddress!.Trim();
        var message = new MimeMessage { Subject = mail.Subject, Date = now };
        message.From.Add(new MailboxAddress(options.FromName, from));
        message.To.Add(new MailboxAddress(mail.ToName ?? string.Empty, mail.To.Trim()));
        message.MessageId = MimeUtils.GenerateMessageId(from[(from.LastIndexOf('@') + 1)..]);
        message.Headers.Add("Auto-Submitted", "auto-generated");
        message.Body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html }.ToMessageBody();
        return message;
    }
}
