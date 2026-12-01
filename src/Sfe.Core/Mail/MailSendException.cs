namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// A message not sent, with why in a sentence for an administrator (the SMTP server's answer as it gave it).
/// </summary>
/// <param name="permanent">
/// Trying again won't help (a login refused, an address the server refuses, settings missing); otherwise the server
/// could not be reached or asked to try later.
/// </param>
public sealed class MailSendException(string message, bool permanent, Exception? inner = null)
    : Exception(message, inner)
{
    public bool Permanent { get; } = permanent;
}
