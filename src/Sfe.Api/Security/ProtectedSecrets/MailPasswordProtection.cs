using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Mail;

namespace Otools.Net.Sfe.Api.Security.ProtectedSecrets;

/// <summary>
/// The SMTP password typed on the administration page, protected with the server's Data Protection keys (the keys
/// folder, <see cref="SecurityServiceCollectionExtensions"/>) under its own purpose: the file alone holds nothing
/// usable.
/// </summary>
public sealed class MailPasswordProtection(IDataProtectionProvider provider) : IMailPasswordProtector
{
    /// <summary>The data protection purpose of the SMTP password.</summary>
    public const string Purpose = "Sfe.Mail.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    /// <inheritdoc/>
    public string Protect(string password) => _protector.Protect(password);

    /// <inheritdoc/>
    public string? Unprotect(string protectedPassword)
    {
        try
        {
            return _protector.Unprotect(protectedPassword);
        }
        catch (CryptographicException)
        {
            // Other keys (a backup restored without its keys folder), or not protected text at all.
            return null;
        }
    }
}
