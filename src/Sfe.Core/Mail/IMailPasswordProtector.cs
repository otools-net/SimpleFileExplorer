namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// Protects the SMTP password typed on the administration page with the server's Data Protection keys (the Api's
/// <c>MailPasswordProtection</c>, purpose <c>Sfe.Mail.v1</c>): the file alone gives nobody the password.
/// </summary>
public interface IMailPasswordProtector
{
    /// <summary><paramref name="password"/>, protected.</summary>
    string Protect(string password);

    /// <summary>The password; null when <paramref name="protectedPassword"/> was made with other keys.</summary>
    string? Unprotect(string protectedPassword);
}
