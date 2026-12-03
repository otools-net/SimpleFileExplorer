using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// What a person pastes into SFTP's sign-in form: private keys whose line breaks the one-line field lost
/// (<see cref="SftpKeys"/>) and fingerprints copied with what surrounds them (<see cref="SftpHostKeys"/>).
/// </summary>
[TestClass]
public sealed class SftpKeysTests
{
    [TestMethod]
    [DataRow(" ")]
    [DataRow("")]
    [DataRow("\r\n")]
    public void AKeysLinesAreMadeAgain(string lineBreak)
    {
        var pasted = FakeSftp.Key.Trim().ReplaceLineEndings(lineBreak);

        Assert.AreEqual(FakeSftp.Key, SftpKeys.Normalize(pasted));
    }

    [TestMethod]
    public void AnOldEncryptedPemKeepsItsHeaderLines()
    {
        var key = """
            -----BEGIN RSA PRIVATE KEY-----
            Proc-Type: 4,ENCRYPTED
            DEK-Info: AES-128-CBC,8A1B2C3D4E5F60718293A4B5C6D7E8F9

            MIIEpAIBAAKCAQEAs0meFakeBody
            -----END RSA PRIVATE KEY-----

            """.ReplaceLineEndings("\n"); // LF as SftpKeys makes it, whatever the checkout's line endings

        Assert.AreEqual(key, SftpKeys.Normalize(key.ReplaceLineEndings(" ")));
    }

    [TestMethod]
    [DataRow("ssh-rsa AAAAB3NzaC1yc2E")]
    [DataRow("-----BEGIN OPENSSH PRIVATE KEY----- abc")]
    [DataRow("")]
    public void WhatIsNoKeyIsRefused(string pasted)
    {
        Assert.IsNull(SftpKeys.Normalize(pasted));
    }

    [TestMethod]
    [DataRow("SHA256:abc+/9")]
    [DataRow("abc+/9")]
    [DataRow("ssh-ed25519 SHA256:abc+/9,")]
    [DataRow(" sha256:abc+/9=. ")]
    public void AFingerprintIsKeptAsSshShowsIt(string typed)
    {
        Assert.AreEqual("SHA256:abc+/9", SftpHostKeys.Normalize(typed));
        Assert.IsTrue(SftpHostKeys.Matches(SftpHostKeys.Normalize(typed), "abc+/9="));
    }

    [TestMethod]
    public void NothingTypedIsNoFingerprint()
    {
        Assert.IsNull(SftpHostKeys.Normalize("  "));
        Assert.IsFalse(SftpHostKeys.Matches(null, "abc"));
        Assert.IsFalse(SftpHostKeys.Matches("SHA256:ABC", "abc"));
    }
}
