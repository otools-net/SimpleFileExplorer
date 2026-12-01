using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Core.Options;

/// <summary>
/// Sending e-mail (password resets, notices to accounts): how, and from which address. Server settings, on the
/// administration page but for <see cref="Password"/> and <see cref="Folder"/> (agents/docs/features/mail.md).
/// </summary>
public sealed class MailOptions
{
    public const int DefaultPort = 587;
    public const int MaxNameLength = 100;
    public const int MaxUserNameLength = 256;

    /// <summary>The longest host name (RFC 1035).</summary>
    public const int MaxHostLength = 253;

    public MailTransport Transport { get; set; } = MailTransport.None;

    /// <summary>The SMTP server's name or address (<c>smtp.example.com</c>).</summary>
    public string? Host { get; set; }

    public int Port { get; set; } = DefaultPort;

    public MailSecurity Security { get; set; } = MailSecurity.Auto;

    /// <summary>The SMTP account; empty: the server takes mail without signing in (a relay of the network).</summary>
    public string? UserName { get; set; }

    /// <summary>
    /// The SMTP account's password, from the configuration only (the environment, for Docker), used as it is. It wins
    /// over one typed on the administration page, which is kept protected (<see cref="MailPassword"/>).
    /// </summary>
    public string? Password { get; set; }

    /// <summary>The sender's address (<c>sfe@example.com</c>); many providers require their account's own.</summary>
    public string? FromAddress { get; set; }

    /// <summary>The sender's name shown by mail programs.</summary>
    public string FromName { get; set; } = "SFE";

    /// <summary>
    /// Where <see cref="MailTransport.Folder"/> writes its messages, relative to the content root; configuration only
    /// (where the server writes files is decided by whoever runs it). The messages hold reset codes: readable by the
    /// server's account only.
    /// </summary>
    public string Folder { get; set; } = "data/mail";

    /// <summary>
    /// The address people open SFE at (<c>https://files.example.com/</c>), for the links in messages; none: messages
    /// carry codes only. Never taken from a request (its Host header is the sender's to choose: plan D3).
    /// </summary>
    public string? PublicAddress { get; set; }

    /// <summary>Which accounts may reset a forgotten password by e-mail (plan D5).</summary>
    public MailResetFor ResetFor { get; set; } = MailResetFor.Everyone;

    /// <summary>
    /// Why no mail can be sent with these settings, in a sentence for an administrator; null when it can (or when
    /// <see cref="Transport"/> is <see cref="MailTransport.None"/>: nothing is to be sent).
    /// </summary>
    public string? Problem()
    {
        if (Transport == MailTransport.None)
            return null;
        if (!MailAddresses.IsAddress(FromAddress))
            return "No sender address is set for e-mail.";
        if (Transport == MailTransport.Smtp && string.IsNullOrWhiteSpace(Host))
            return "No SMTP server is set for e-mail.";
        return Transport == MailTransport.Folder && string.IsNullOrWhiteSpace(Folder)
            ? "No folder is set for the e-mail written to files."
            : null;
    }
}
