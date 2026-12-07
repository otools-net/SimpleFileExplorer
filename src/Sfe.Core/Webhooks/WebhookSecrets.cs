using System.Security.Cryptography;

namespace Otools.Net.Sfe.Core.Webhooks;

/// <summary>
/// A webhook's signing secret, written as the Standard Webhooks specification has it: <c>whsec_</c> and the key's
/// bytes in base64 (agents/docs/features/webhooks.md).
/// </summary>
public static class WebhookSecrets
{
    /// <summary>What every secret starts with.</summary>
    public const string Prefix = "whsec_";

    /// <summary>The key's length in bytes.</summary>
    public const int KeyLength = 32;

    /// <summary>A new random secret.</summary>
    public static string New() => Prefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyLength));

    /// <summary>The key the secret holds: the bytes after its prefix.</summary>
    public static byte[] KeyOf(string secret) =>
        Convert.FromBase64String(
            secret.StartsWith(Prefix, StringComparison.Ordinal) ? secret[Prefix.Length..] : secret
        );
}
