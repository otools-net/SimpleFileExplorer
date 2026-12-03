using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Otools.Net.Sfe.Core.Access.TwoStep;

namespace Otools.Net.Sfe.Api.Security.ProtectedSecrets;

/// <summary>Second-step secrets protected with the server's Data Protection keys (purpose of their own).</summary>
public sealed class SecondStepSecrets(IDataProtectionProvider provider) : ISecondStepProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Sfe.SecondStep.v1");

    /// <inheritdoc/>
    public string Protect(byte[] secret) => Convert.ToBase64String(_protector.Protect(secret));

    /// <inheritdoc/>
    public byte[]? Unprotect(string protectedSecret)
    {
        try
        {
            return _protector.Unprotect(Convert.FromBase64String(protectedSecret));
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
