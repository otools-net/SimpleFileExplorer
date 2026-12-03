using MimeKit;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>One way of sending mail (<see cref="MailTransport"/>); <see cref="MailSending"/> picks it.</summary>
public interface IMailSender
{
    /// <summary>The way of sending it is.</summary>
    MailTransport Transport { get; }

    /// <summary>Sends <paramref name="message"/> with the settings in effect, <paramref name="options"/>.</summary>
    /// <exception cref="MailSendException">Not sent; whether trying again may help is in it.</exception>
    Task SendAsync(MimeMessage message, MailOptions options, CancellationToken cancellationToken);
}
