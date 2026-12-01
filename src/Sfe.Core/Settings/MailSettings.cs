using Otools.Net.Sfe.Core.Mail;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Settings;

/// <summary>
/// The editable part of <see cref="MailOptions"/>: server settings, for its administrators. The password is typed apart
/// and kept protected (<see cref="MailPassword"/>); the folder of <see cref="MailTransport.Folder"/> stays in the
/// configuration.
/// </summary>
public sealed class MailSettings
{
    /// <inheritdoc cref="MailOptions.Transport"/>
    public MailTransport Transport { get; set; }

    /// <inheritdoc cref="MailOptions.Host"/>
    public string? Host { get; set; }

    /// <inheritdoc cref="MailOptions.Port"/>
    public int Port { get; set; }

    /// <inheritdoc cref="MailOptions.Security"/>
    public MailSecurity Security { get; set; }

    /// <inheritdoc cref="MailOptions.UserName"/>
    public string? UserName { get; set; }

    /// <inheritdoc cref="MailOptions.FromAddress"/>
    public string? FromAddress { get; set; }

    /// <inheritdoc cref="MailOptions.FromName"/>
    public string FromName { get; set; } = string.Empty;

    /// <inheritdoc cref="MailOptions.ResetFor"/>
    public MailResetFor ResetFor { get; set; }

    /// <inheritdoc cref="MailOptions.PublicAddress"/>
    public string? PublicAddress { get; set; }

    public static MailSettings From(MailOptions options) =>
        new()
        {
            Transport = options.Transport,
            Host = options.Host,
            Port = options.Port,
            Security = options.Security,
            UserName = options.UserName,
            FromAddress = options.FromAddress,
            FromName = options.FromName,
            ResetFor = options.ResetFor,
            PublicAddress = options.PublicAddress,
        };

    public void ApplyTo(MailOptions options)
    {
        options.Transport = Transport;
        options.Host = Host;
        options.Port = Port;
        options.Security = Security;
        options.UserName = UserName;
        options.FromAddress = FromAddress;
        options.FromName = FromName;
        options.ResetFor = ResetFor;
        options.PublicAddress = PublicAddress;
    }

    /// <summary>Trimmed; empty texts as null (the sender's name as empty).</summary>
    public void Normalize()
    {
        Host = Text(Host);
        UserName = Text(UserName);
        FromAddress = Text(FromAddress);
        PublicAddress = Text(PublicAddress);
        FromName = FromName?.Trim() ?? string.Empty;

        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// What is wrong with each value, by setting key; nothing when they are fine. Each value alone: every save of any
    /// setting checks them all, so settings left incomplete in the configuration must not block it. What is missing
    /// for mail to go is <see cref="MailOptions.Problem"/>.
    /// </summary>
    public IEnumerable<(string Key, string Message)> Errors()
    {
        if (!Enum.IsDefined(Transport))
            yield return ("mail.transport", "Choose how e-mail is sent from the list.");
        if (!Enum.IsDefined(Security))
            yield return ("mail.security", "Choose the encryption from the list.");
        if (!Enum.IsDefined(ResetFor))
            yield return ("mail.resetFor", "Choose from the list who can reset a password by e-mail.");
        if (Port is < 1 or > 65535)
            yield return ("mail.port", "The port is a number from 1 to 65535 (587 for most providers).");
        if (!IsHost(Host))
            yield return ("mail.host", "The SMTP server's name, as the provider gives it (smtp.example.com).");
        if (FromAddress is not null && !MailAddresses.IsAddress(FromAddress))
            yield return ("mail.fromAddress", "One e-mail address (sfe@example.com), often the SMTP account's own.");
        if (PublicAddress is not null && !PublicAddresses.IsAddress(PublicAddress))
        {
            yield return (
                "mail.publicAddress",
                "The address where people open SFE, starting with https:// (https://files.example.com/)."
            );
        }
        if (!IsLine(FromName, MailOptions.MaxNameLength))
            yield return ("mail.fromName", $"A name of at most {MailOptions.MaxNameLength} characters, on one line.");
        if (!IsLine(UserName, MailOptions.MaxUserNameLength))
        {
            yield return (
                "mail.userName",
                $"The SMTP account's name, at most {MailOptions.MaxUserNameLength} characters, on one line."
            );
        }
    }

    /// <summary>Empty, or a name or address with no space nor control character.</summary>
    private static bool IsHost(string? host) =>
        host is null
        || (host.Length <= MailOptions.MaxHostLength && !host.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)));

    private static bool IsLine(string? text, int maxLength) =>
        text is null || (text.Length <= maxLength && !text.Any(char.IsControl));
}
