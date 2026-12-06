using System.Security.Cryptography;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// A credential's public key in COSE form (RFC 9053, WebAuthn §5.8.5), as an authenticator gives it: ES256 (an EC2
/// key on P-256) or RS256 (an RSA key, PKCS#1 v1.5 with SHA-256), the two every browser asks for and .NET checks
/// itself. Other algorithms are refused when the passkey is made.
/// </summary>
public sealed class CoseKey
{
    /// <summary>COSE's number of ES256.</summary>
    public const long Es256 = -7;

    /// <summary>COSE's number of RS256.</summary>
    public const long Rs256 = -257;

    /// <summary>The algorithms SFE asks authenticators for, preferred first.</summary>
    public static readonly IReadOnlyList<long> Algorithms = [Es256, Rs256];

    private const long KeyType = 1;
    private const long Algorithm = 3;
    private const long Ec2 = 2;
    private const long Rsa = 3;
    private const long P256 = 1;

    private readonly ECParameters? _ec;
    private readonly RSAParameters? _rsa;

    private CoseKey(long algorithm, ECParameters? ec, RSAParameters? rsa)
    {
        Alg = algorithm;
        _ec = ec;
        _rsa = rsa;
    }

    /// <summary>The COSE algorithm the key signs with.</summary>
    public long Alg { get; }

    /// <summary>The key of a CBOR map; <see cref="FormatException"/> when it is not an ES256 or RS256 key.</summary>
    public static CoseKey Parse(object? cbor)
    {
        if (cbor is not Dictionary<object, object?> map)
            throw new FormatException("The public key is not a COSE key.");
        var type = map.GetValueOrDefault(KeyType) as long?;
        var algorithm = map.GetValueOrDefault(Algorithm) as long?;
        return (type, algorithm) switch
        {
            (Ec2, Es256) => new CoseKey(Es256, Ec(map), null),
            (Rsa, Rs256) => new CoseKey(Rs256, null, RsaKey(map)),
            _ => throw new FormatException("Only ES256 and RS256 passkeys are taken."),
        };
    }

    /// <summary>The key kept in a passkey's row (its COSE bytes).</summary>
    public static CoseKey FromBytes(byte[] cose) => Parse(CborDecoder.DecodeWhole(cose));

    /// <summary>Whether <paramref name="signature"/> is the key's signature of <paramref name="data"/>.</summary>
    public bool Verify(byte[] data, byte[] signature)
    {
        try
        {
            if (_ec is { } ec)
            {
                using var key = ECDsa.Create(ec);
                // WebAuthn's ECDSA signatures are DER sequences (§6.5.6), not the raw r|s of .NET's default.
                return key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            }
            using var rsa = RSA.Create(_rsa!.Value);
            return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static ECParameters Ec(Dictionary<object, object?> map)
    {
        if (
            map.GetValueOrDefault(-1L) as long? != P256
            || map.GetValueOrDefault(-2L) is not byte[] { Length: 32 } x
            || map.GetValueOrDefault(-3L) is not byte[] { Length: 32 } y
        )
        {
            throw new FormatException("An ES256 key needs a P-256 point.");
        }
        var parameters = new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = x, Y = y },
        };
        try
        {
            // Refuses a point off the curve now rather than at the first sign-in.
            using var check = ECDsa.Create(parameters);
        }
        catch (CryptographicException e)
        {
            throw new FormatException("The ES256 key's point is not on P-256.", e);
        }
        return parameters;
    }

    private static RSAParameters RsaKey(Dictionary<object, object?> map)
    {
        if (
            map.GetValueOrDefault(-1L) is not byte[] { Length: >= 256 and <= 512 } modulus
            || map.GetValueOrDefault(-2L) is not byte[] { Length: > 0 and <= 8 } exponent
        )
        {
            throw new FormatException("An RS256 key needs a modulus of 2048 to 4096 bits and an exponent.");
        }
        return new RSAParameters { Modulus = modulus, Exponent = exponent };
    }
}
