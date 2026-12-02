using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// The FTPS server's certificate. One this computer trusts for the name typed (as a web site's) is taken as it is,
/// renewals included. Another (made by the server itself, as NAS do) is shown on the first try by its SHA-256
/// fingerprint, as <c>openssl x509 -fingerprint -sha256</c> shows it, typed back by the person once checked, kept with
/// the connection and compared at each connection before the name and password are sent.
/// </summary>
public static class FtpCertificates
{
    /// <summary>What a fingerprint as kept starts with.</summary>
    public const string Prefix = "SHA256:";

    /// <summary>The certificate's fingerprint as kept: <c>SHA256:</c> and 64 hexadecimal digits.</summary>
    public static string FingerprintOf(X509Certificate certificate) =>
        Prefix + Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));

    /// <summary>A fingerprint as kept, its digits in pairs (<c>SHA256:AB:CD:…</c>) as tools show them.</summary>
    public static string Shown(string fingerprint)
    {
        var digits = fingerprint.StartsWith(Prefix, StringComparison.Ordinal)
            ? fingerprint[Prefix.Length..]
            : fingerprint;
        return Prefix + string.Join(':', digits.Chunk(2).Select(pair => new string(pair)));
    }

    /// <summary>
    /// A fingerprint as typed or copied (with or without <c>SHA256</c>, <c>Fingerprint=</c>, colons, spaces, a
    /// sentence's dot after it), as kept; null when nothing is typed.
    /// </summary>
    public static string? Normalize(string? typed)
    {
        var text = typed?.Trim() ?? "";
        var start = text.IndexOf("SHA256", StringComparison.OrdinalIgnoreCase);
        if (start >= 0)
            text = text[(start + "SHA256".Length)..];
        text = text.TrimStart(':', ' ');
        if (text.StartsWith("Fingerprint=", StringComparison.OrdinalIgnoreCase))
            text = text["Fingerprint=".Length..];
        var digits = new string([.. text.TrimEnd('.', ',').Where(c => c is not (':' or ' '))]).ToUpperInvariant();
        return digits.Length == 0 ? null : Prefix + digits;
    }

    /// <summary>
    /// The certificate is taken: trusted by this computer for <paramref name="host"/> (the name typed, not the address
    /// connected to), or the one the person accepted.
    /// </summary>
    public static bool Trusts(SslPolicyErrors errors, bool nameMatches, string fingerprint, string? accepted)
    {
        // SFE connects to the address it resolved: the name is checked against the one typed instead.
        var chainErrors = errors & ~SslPolicyErrors.RemoteCertificateNameMismatch;
        return chainErrors == SslPolicyErrors.None && nameMatches
            || string.Equals(fingerprint, accepted, StringComparison.Ordinal);
    }

    /// <summary>The certificate names <paramref name="host"/> (a name or an address).</summary>
    public static bool Names(X509Certificate certificate, string host)
    {
        using var read = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return read.MatchesHostname(host);
    }

    /// <summary>What the person reads when the certificate was not typed yet, or another was.</summary>
    public static string Unchecked(string? typed, string seen) =>
        typed is null
            ? $"This computer doesn't trust the server's certificate (one it made itself?). Make sure {Shown(seen)} "
                + "is its own (ask whoever runs it), then copy it into “Server's certificate” and continue."
            : $"The server shows the certificate {Shown(seen)}, not the one typed: make sure it is the server's own "
                + "before connecting (ask whoever runs it).";

    /// <summary>The certificate changed since the connection was made, and this computer doesn't trust the new one.
    /// </summary>
    public const string Changed =
        "The server shows another certificate than when the connection was made: sign in again to check the new one.";
}
