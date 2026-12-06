using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// The token of a public share, in its link <c>&lt;app&gt;/share#&lt;token&gt;</c>: an 8-byte random lookup
/// (11 base64url characters) that finds the row, then a 24-byte random secret (32 characters) of which only the
/// SHA-256 is stored. Random bytes need no slow hash: there is nothing to guess from. As access tokens
/// (<see cref="TokensAndLinks.AccessTokenSecret"/>), in another shape so that neither is taken for the other.
/// </summary>
public static class PublicShareToken
{
    private const int LookupBytes = 8;
    private const int SecretBytes = 24;
    private static readonly SearchValues<char> Alphabet = SearchValues.Create(
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"
    );
    private static readonly int SecretLength = Base64Url.GetEncodedLength(SecretBytes);

    /// <summary>The length of every token (43).</summary>
    public static readonly int Length = PublicShare.LookupLength + SecretLength;

    /// <summary>A new token: its lookup, its secret (to protect for the owner) and the secret's hash.</summary>
    public static (string Lookup, string Secret, byte[] Hash) New()
    {
        var lookup = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(LookupBytes));
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        return (lookup, Base64Url.EncodeToString(secret), SHA256.HashData(secret));
    }

    /// <summary>The token of a lookup and a secret, as the link carries it.</summary>
    public static string Of(string lookup, string secret) => lookup + secret;

    /// <summary>
    /// Splits a presented token into its lookup and its secret's hash; false for anything not in the form.
    /// </summary>
    public static bool TryParse(string? presented, out string lookup, out byte[] hash)
    {
        lookup = string.Empty;
        hash = [];
        // Base64Url's decoder throws on a character outside its alphabet: those are refused first.
        if (presented is null || presented.Length != Length || presented.AsSpan().ContainsAnyExcept(Alphabet))
            return false;

        var lookupPart = presented.AsSpan(0, PublicShare.LookupLength);
        Span<byte> lookupBytes = stackalloc byte[LookupBytes];
        if (
            !Base64Url.TryDecodeFromChars(lookupPart, lookupBytes, out var lookupWritten)
            || lookupWritten != LookupBytes
        )
        {
            return false;
        }

        var secret = new byte[SecretBytes];
        var isSecret =
            Base64Url.TryDecodeFromChars(presented.AsSpan(PublicShare.LookupLength), secret, out var written)
            && written == SecretBytes;
        if (!isSecret)
            return false;

        lookup = lookupPart.ToString();
        hash = SHA256.HashData(secret);
        return true;
    }

    /// <summary>
    /// Compares two hashes in a time that doesn't depend on where they differ; an unknown lookup is compared with
    /// <see cref="NoHash"/>, so that it costs the same.
    /// </summary>
    public static bool Matches(byte[] presented, byte[] stored) =>
        CryptographicOperations.FixedTimeEquals(presented, stored);

    /// <summary>The hash an unknown lookup is compared with.</summary>
    public static byte[] NoHash => new byte[PublicShare.HashLength];
}
