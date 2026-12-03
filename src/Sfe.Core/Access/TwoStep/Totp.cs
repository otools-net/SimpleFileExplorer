using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Access.TwoStep;

/// <summary>
/// Time-based one-time passwords (RFC 6238 over RFC 4226, HMAC-SHA1, 6 digits, 30 seconds): what authenticator apps
/// (Aegis, Google Authenticator, 1Password…) make from a shared secret. Forty lines rather than a package: the
/// algorithm is short and fixed, and the RFC's vectors test it (<c>TotpTests</c>).
/// </summary>
public static class Totp
{
    /// <summary>Digits of a code.</summary>
    public const int Digits = 6;

    /// <summary>Seconds a code lasts.</summary>
    public const int StepSeconds = 30;

    /// <summary>Steps accepted on each side of now: a phone's clock a little off, a code typed as it changes.</summary>
    public const int Window = 1;

    /// <summary>A new secret: 160 random bits, as RFC 4226 advises.</summary>
    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(20);

    /// <summary>The time step of <paramref name="when"/>.</summary>
    public static long StepOf(DateTimeOffset when) => when.ToUnixTimeSeconds() / StepSeconds;

    /// <summary>The code of <paramref name="secret"/> at time step <paramref name="step"/>.</summary>
    public static string Code(byte[] secret, long step, int digits = Digits)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[^1] & 0x0f;
        var binary = BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & 0x7fffffff;
        return (binary % (int)Math.Pow(10, digits)).ToString(new string('0', digits));
    }

    /// <summary>
    /// The time step <paramref name="code"/> belongs to, within <see cref="Window"/> of <paramref name="now"/> and
    /// after <paramref name="lastUsed"/> (a code is never taken twice); null when none.
    /// </summary>
    public static long? Match(byte[] secret, string? code, DateTimeOffset now, long? lastUsed)
    {
        var typed = new string((code ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (typed.Length != Digits)
            return null;
        var current = StepOf(now);
        for (var step = current - Window; step <= current + Window; step++)
        {
            if (
                step > (lastUsed ?? long.MinValue)
                && CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(Code(secret, step)),
                    Encoding.ASCII.GetBytes(typed)
                )
            )
            {
                return step;
            }
        }
        return null;
    }

    /// <summary>The <c>otpauth://</c> address an authenticator app reads from a QR code.</summary>
    public static string Address(byte[] secret, string issuer, string account) =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}"
        + $"?secret={Base32.Encode(secret)}&issuer={Uri.EscapeDataString(issuer)}"
        + $"&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
}
