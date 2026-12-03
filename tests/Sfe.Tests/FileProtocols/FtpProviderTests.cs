using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Ftp;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="FtpProvider"/>'s sign-in against <see cref="FakeFtp"/>: addresses read (explicit TLS by default,
/// <c>ftps://</c> implicit), a certificate this computer doesn't trust shown on the first try and asked back, a
/// certificate changed later ending the sign-in, plain FTP only when ticked, names and passwords refused, the folder of
/// the address or the home, what the connection keeps. Fingerprints and trust: <see cref="FtpCertificatesTests"/>.
/// </summary>
[TestClass]
public sealed class FtpProviderTests
{
    private readonly FakeFtp _ftp = new();
    private FtpProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _provider = new FtpProvider(_ftp);

    [TestMethod]
    [DataRow("nas.example", "nas.example", 21, null, false)]
    [DataRow("nas.example:2121", "nas.example", 2121, null, false)]
    [DataRow("ftp://nas.example:2121/volume1/Photos/", "nas.example", 2121, "/volume1/Photos", false)]
    [DataRow("ftp://nas.example/My%20Files", "nas.example", 21, "/My Files", false)]
    [DataRow("ftps://nas.example", "nas.example", 990, null, true)]
    [DataRow("ftps://nas.example:2990/a", "nas.example", 2990, "/a", true)]
    [DataRow("[2001:db8::1]:2121", "2001:db8::1", 2121, null, false)]
    public void AddressesAreRead(string typed, string host, int port, string? folder, bool isImplicit)
    {
        Assert.AreEqual(new FtpAddress(host, port, folder, isImplicit), FtpAddress.Parse(typed));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("sftp://nas.example/")]
    [DataRow("ftp://ann@nas.example")]
    [DataRow("ftp://nas.example/?x=1")]
    [DataRow("nas example")]
    public void OtherAddressesAreRefused(string typed)
    {
        Assert.IsNull(FtpAddress.Parse(typed));
    }

    [TestMethod]
    public async Task AnUntrustedCertificateIsShownOnTheFirstTry()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(), Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        Assert.Contains(FtpCertificates.Shown(FakeFtp.Fingerprint), refused.Message);
        Assert.Contains("“Server's certificate”", refused.Message);
        Assert.AreEqual(FtpSecurity.Explicit, _ftp.Connects.Single().Security);
    }

    [TestMethod]
    public async Task TheCertificateCopiedBackSignsInOnTheHome()
    {
        var step = await _provider.BeginSignInAsync(
            Start(("certificate", FtpCertificates.Shown(FakeFtp.Fingerprint))),
            Token
        );

        var grant = step.Grant!;
        Assert.AreEqual(("ann on nas.example", "ann@nas.example"), (grant.Account, grant.AccountId));
        var kept = FtpCredentials.Read(grant.Credentials);
        Assert.AreEqual(("nas.example", 21, FakeFtp.Password), (kept.Host, kept.Port, kept.Password));
        Assert.AreEqual((FakeFtp.Fingerprint, FakeFileServer.HomeFolder), (kept.Certificate, kept.Folder));
        Assert.AreEqual(1, _ftp.Server.Disposed);
    }

    [TestMethod]
    public async Task ATrustedCertificateSignsInWithNothingKept()
    {
        _ftp.Trusted = true;

        var step = await _provider.BeginSignInAsync(Start(("address", "ftps://nas.example")), Token);

        var kept = FtpCredentials.Read(step.Grant!.Credentials);
        Assert.AreEqual((FtpSecurity.Implicit, 990, (string?)null), (kept.Security, kept.Port, kept.Certificate));
        Assert.AreEqual("ann on nas.example", step.Grant.Account);
    }

    [TestMethod]
    public async Task AnotherCertificateTypedIsRefusedNamingTheServers()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("certificate", "SHA256:AB:CD")), Token)
        );

        var shown = FtpCertificates.Shown(FakeFtp.Fingerprint);
        Assert.StartsWith($"The server shows the certificate {shown}, not the one typed", refused.Message);
    }

    [TestMethod]
    public async Task PlainFtpIsUsedOnlyWhenTicked()
    {
        _ftp.OffersTls = false;

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(), Token)
        );
        var step = await _provider.BeginSignInAsync(Start(("plain", "true"), ("certificate", "SHA256:AB")), Token);
        var implicitPlain = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("plain", "true"), ("address", "ftps://nas.example")), Token)
        );

        Assert.Contains("“Plain FTP”", refused.Message);
        var kept = FtpCredentials.Read(step.Grant!.Credentials);
        Assert.AreEqual((FtpSecurity.Plain, (string?)null), (kept.Security, kept.Certificate));
        Assert.StartsWith("An ftps:// address is always secure", implicitPlain.Message);
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefused()
    {
        _ftp.Trusted = true;

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", "wrong")), Token)
        );

        Assert.AreEqual((RemoteErrorKind.Refused, FtpSignIn.RefusedProblem), (refused.Kind, refused.Message));
    }

    [TestMethod]
    public async Task TheAddressesFolderIsTheConnectionsAndMustBeAFolder()
    {
        _ftp.Trusted = true;
        _ftp.Server.Folder("/volume1/Photos");
        _ftp.Server.File("/volume1/notes.txt");

        var step = await _provider.BeginSignInAsync(Start(("address", "nas.example:2121/volume1/Photos")), Token);
        var file = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("address", "nas.example/volume1/notes.txt")), Token)
        );

        var kept = FtpCredentials.Read(step.Grant!.Credentials);
        Assert.AreEqual(
            ("/volume1/Photos", 2121, "ann on nas.example:2121"),
            (kept.Folder, kept.Port, step.Grant.Account)
        );
        Assert.AreEqual("That address is a file's, not a folder's.", file.Message);
    }

    [TestMethod]
    [DataRow("address", "nas example", "Type the server's name or address")]
    [DataRow("name", " ", "Type the user name.")]
    [DataRow("password", "", "Type the password.")]
    public async Task WhatIsMissingIsSaidBeforeAnyCall(string field, string value, string message)
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start((field, value)), Token)
        );

        Assert.StartsWith(message, refused.Message);
        Assert.IsEmpty(_ftp.Connects);
    }

    [TestMethod]
    public async Task ACertificateChangedLaterEndsTheSignIn()
    {
        await using var storage = _provider.Open(FakeFtp.Credentials(), "", new ConnectionOptions());
        _ftp.ServerFingerprint = "SHA256:" + new string('9', 64);

        var ended = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ListAsync("", null, Token));

        Assert.AreEqual((RemoteErrorKind.CredentialsEnded, FtpCertificates.Changed), (ended.Kind, ended.Message));
    }

    [TestMethod]
    public async Task OneSessionServesEveryCallOfAStorageAndTheServersOptionsReachIt()
    {
        _ftp.Server.File($"{FakeFileServer.HomeFolder}/a.txt", "a");
        var options = new ConnectionOptions { AllowPrivateAddresses = true };

        await using (var storage = _provider.Open(FakeFtp.Credentials(), "", options))
        {
            await storage.ListAsync("", null, Token);
            await storage.GetAsync("a.txt", Token);
        }

        Assert.HasCount(1, _ftp.Connects);
        Assert.AreEqual((0, true), (_ftp.Server.Disposed, _ftp.Options!.AllowPrivateAddresses));
    }

    [TestMethod]
    public void OneWayIsOfferedWithPlainFtpAsABox()
    {
        var method = _provider.SignInMethods(new ConnectionOptions()).Single();

        Assert.AreEqual(SignInKind.Password, method.Kind);
        Assert.AreEqual(("plain", SignInFieldType.Check), (method.Fields[^1].Id, method.Fields[^1].Type));
        Assert.IsTrue(_provider.Capabilities is { ServerSideMove: true, ServerSideCopy: false, FreeSpace: false });
    }

    private static SignInStart Start(params (string Id, string Value)[] fields)
    {
        var all = new Dictionary<string, string>
        {
            ["address"] = "nas.example",
            ["name"] = FakeFtp.Name,
            ["password"] = FakeFtp.Password,
        };
        foreach (var (id, value) in fields)
            all[id] = value;
        return new SignInStart(SignInKind.Password, new ConnectionOptions(), null, "state", all);
    }
}
