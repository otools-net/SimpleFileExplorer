using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Access.SingleSignOn;

namespace Otools.Net.Sfe.Api.Security.ProtectedSecrets;

/// <summary>
/// The single sign-on client secret typed on the System page, protected with the server's Data Protection keys under
/// its own purpose: the file alone holds nothing usable.
/// </summary>
public sealed class ClientSecretProtection(IDataProtectionProvider provider) : IClientSecretProtector
{
    /// <summary>The data protection purpose of the client secret.</summary>
    public const string Purpose = "Sfe.SingleSignOn.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    /// <inheritdoc/>
    public string Protect(string secret) => _protector.Protect(secret);

    /// <inheritdoc/>
    public string? Unprotect(string protectedSecret)
    {
        try
        {
            return _protector.Unprotect(protectedSecret);
        }
        catch (CryptographicException)
        {
            // Other keys (a backup restored without its keys folder), or not protected text at all.
            return null;
        }
    }
}
