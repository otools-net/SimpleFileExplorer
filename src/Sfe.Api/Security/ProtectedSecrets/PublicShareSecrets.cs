using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Access.Sharing;

namespace Otools.Net.Sfe.Api.Security.ProtectedSecrets;

/// <summary>
/// The secrets of public shares protected with the server's Data Protection keys (a purpose of their own), so that
/// their owners can copy a link again (agents/docs/features/public-shares.md).
/// </summary>
public sealed class PublicShareSecrets(IDataProtectionProvider provider) : IPublicShareProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Sfe.PublicShare.v1");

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
            return null;
        }
    }
}
