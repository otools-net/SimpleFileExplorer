using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Otools.Net.Sfe.Core.Connections.Ftp;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="FtpCertificates"/>: fingerprints as kept, shown and typed back in their usual forms, which certificate is
/// taken (trusted for the name typed, or the one accepted), names checked against the host typed; and the folder a
/// <c>PWD</c> reply names (<see cref="FtpSession.Quoted"/>).
/// </summary>
[TestClass]
public sealed class FtpCertificatesTests
{
    private const string Digits = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    /// <summary>Half of <see cref="Digits"/> as <c>openssl</c> shows them.</summary>
    private const string Pairs = "01:23:45:67:89:AB:CD:EF:01:23:45:67:89:AB:CD:EF";

    [TestMethod]
    [DataRow("SHA256:" + Digits)]
    [DataRow("sha256 Fingerprint=" + Pairs + ":" + Pairs)]
    [DataRow("  0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef. ")]
    public void FingerprintsAreReadAsTyped(string typed)
    {
        Assert.AreEqual("SHA256:" + Digits, FtpCertificates.Normalize(typed));
    }

    [TestMethod]
    public void AFingerprintIsShownInPairsAndReadBack()
    {
        var shown = FtpCertificates.Shown("SHA256:" + Digits);

        Assert.StartsWith("SHA256:01:23:45:67:89:AB:CD:EF:01", shown);
        Assert.AreEqual("SHA256:" + Digits, FtpCertificates.Normalize(shown));
        Assert.IsNull(FtpCertificates.Normalize("  "));
    }

    [TestMethod]
    public void ACertificateIsTakenWhenTrustedForTheNameOrAccepted()
    {
        const string Seen = "SHA256:" + Digits;
        var mismatch = SslPolicyErrors.RemoteCertificateNameMismatch;
        var chain = SslPolicyErrors.RemoteCertificateChainErrors;

        Assert.IsTrue(FtpCertificates.Trusts(mismatch, true, Seen, null), "the address connected to isn't the name");
        Assert.IsFalse(FtpCertificates.Trusts(SslPolicyErrors.None, false, Seen, null), "another name");
        Assert.IsFalse(FtpCertificates.Trusts(chain, true, Seen, null), "made by the server itself");
        Assert.IsTrue(FtpCertificates.Trusts(chain | mismatch, false, Seen, Seen), "accepted by the person");
        Assert.IsFalse(FtpCertificates.Trusts(chain, true, Seen, "SHA256:00"), "another one accepted");
    }

    [TestMethod]
    public void TheNameTypedIsCheckedAgainstTheCertificate()
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=nas.example", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("nas.example");
        names.AddIpAddress(System.Net.IPAddress.Parse("192.0.2.7"));
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        Assert.IsTrue(FtpCertificates.Names(certificate, "nas.example"));
        Assert.IsTrue(FtpCertificates.Names(certificate, "192.0.2.7"));
        Assert.IsFalse(FtpCertificates.Names(certificate, "other.example"));
        StringAssert.StartsWith(FtpCertificates.FingerprintOf(certificate), "SHA256:");
        Assert.HasCount(7 + 64, FtpCertificates.FingerprintOf(certificate));
    }

    [TestMethod]
    [DataRow("257 \"/home/ann\" is the current directory", "/home/ann")]
    [DataRow("257 \"/a \"\"b\"\"\" created", "/a \"b\"")]
    [DataRow("257 no quotes", null)]
    public void TheFolderOfAPwdReplyIsRead(string reply, string? folder)
    {
        Assert.AreEqual(folder, FtpSession.Quoted(reply));
    }
}
