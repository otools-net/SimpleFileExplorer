namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>
/// The server's certificate is neither trusted by this computer nor the one accepted: nothing was sent to it.
/// <see cref="FtpProvider"/> tells the person what it showed at the sign-in, and that it changed afterwards.
/// </summary>
/// <param name="seen">The certificate's fingerprint (<see cref="FtpCertificates.FingerprintOf"/>).</param>
public sealed class FtpCertificateException(string seen)
    : Exception("The FTP server's certificate is not trusted nor the one accepted.")
{
    /// <summary>The certificate's fingerprint.</summary>
    public string Seen { get; } = seen;
}
