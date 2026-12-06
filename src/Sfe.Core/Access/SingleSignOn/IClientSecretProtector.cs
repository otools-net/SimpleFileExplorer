namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// Protects the single sign-on client secret typed on the System page with the server's Data Protection keys (the
/// Api's <c>ClientSecretProtection</c>, purpose <c>Sfe.SingleSignOn.v1</c>): the file alone gives nobody the secret.
/// </summary>
public interface IClientSecretProtector
{
    /// <summary><paramref name="secret"/>, protected.</summary>
    string Protect(string secret);

    /// <summary>The secret; null when <paramref name="protectedSecret"/> was made with other keys.</summary>
    string? Unprotect(string protectedSecret);
}
