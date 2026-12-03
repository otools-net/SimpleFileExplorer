using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="SftpProvider"/>'s sign-in against <see cref="FakeSftp"/>: addresses read, the server's key shown on the
/// first try and asked back, a key changed later ending the sign-in, names and passwords or keys refused, the folder
/// of the address or the home, what the connection keeps. Pasted keys and fingerprints: <see cref="SftpKeysTests"/>.
/// </summary>
[TestClass]
public sealed class SftpProviderTests
{
    private readonly FakeSftp _sftp = new();
    private SftpProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _provider = new SftpProvider(_sftp);

    [TestMethod]
    [DataRow("nas.example", "nas.example", 22, null)]
    [DataRow("nas.example:2222", "nas.example", 2222, null)]
    [DataRow("sftp://nas.example:2222/volume1/Photos/", "nas.example", 2222, "/volume1/Photos")]
    [DataRow("sftp://nas.example/My%20Files", "nas.example", 22, "/My Files")]
    [DataRow("[2001:db8::1]:2222", "2001:db8::1", 2222, null)]
    [DataRow(" 192.0.2.7 ", "192.0.2.7", 22, null)]
    public void AddressesAreRead(string typed, string host, int port, string? folder)
    {
        Assert.AreEqual(new SftpAddress(host, port, folder), SftpAddress.Parse(typed));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("https://nas.example/")]
    [DataRow("sftp://ann@nas.example")]
    [DataRow("sftp://nas.example/?x=1")]
    [DataRow("nas example")]
    public void OtherAddressesAreRefused(string typed)
    {
        Assert.IsNull(SftpAddress.Parse(typed));
    }

    [TestMethod]
    public async Task TheFirstTryShowsTheServersKeyAndSendsNothing()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(), Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        Assert.Contains(FakeSftp.Shown, refused.Message);
        Assert.Contains("“Server's key”", refused.Message);
        Assert.IsNull(_sftp.Connects.Single().HostKey);
    }

    [TestMethod]
    public async Task TheKeyCopiedBackSignsInOnTheHome()
    {
        var step = await _provider.BeginSignInAsync(Start(hostKey: FakeSftp.Shown), Token);

        var grant = step.Grant!;
        Assert.AreEqual(("ann on nas.example", "ann@nas.example"), (grant.Account, grant.AccountId));
        var kept = SftpCredentials.Read(grant.Credentials);
        Assert.AreEqual(("nas.example", 22, FakeSftp.Password), (kept.Host, kept.Port, kept.Password));
        Assert.AreEqual(("SHA256:" + FakeSftp.Fingerprint, FakeFileServer.HomeFolder), (kept.HostKey, kept.Folder));
        Assert.AreEqual(1, _sftp.Server.Disposed);
    }

    [TestMethod]
    public async Task AnotherKeyTypedIsRefusedNamingTheServers()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(hostKey: "SHA256:somethingElse"), Token)
        );

        Assert.StartsWith($"The server shows the key {FakeSftp.Shown}, not the one typed", refused.Message);
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(password: "wrong", hostKey: FakeSftp.Shown), Token)
        );

        Assert.AreEqual(
            (RemoteErrorKind.Refused, "The server refused the name, password or key."),
            (refused.Kind, refused.Message)
        );
    }

    [TestMethod]
    public async Task AKeyPastedOnOneLineSignsIn()
    {
        var pasted = FakeSftp.Key.ReplaceLineEndings(" ");
        var start = Start(hostKey: FakeSftp.Shown) with
        {
            Kind = SignInKind.Key,
            Fields = Fields(("key", pasted), ("hostKey", FakeSftp.Shown)),
        };

        var step = await _provider.BeginSignInAsync(start, Token);

        var kept = SftpCredentials.Read(step.Grant!.Credentials);
        Assert.AreEqual((FakeSftp.Key, (string?)null), (kept.Key, kept.Password));
    }

    [TestMethod]
    public async Task TheAddressesFolderIsTheConnectionsAndMustBeAFolder()
    {
        _sftp.Server.Folder("/volume1/Photos");
        _sftp.Server.File("/volume1/notes.txt");

        var step = await _provider.BeginSignInAsync(
            Start("nas.example:2222/volume1/Photos", hostKey: FakeSftp.Shown),
            Token
        );
        var file = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start("nas.example/volume1/notes.txt", hostKey: FakeSftp.Shown), Token)
        );
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start("nas.example/nowhere", hostKey: FakeSftp.Shown), Token)
        );

        var kept = SftpCredentials.Read(step.Grant!.Credentials);
        Assert.AreEqual(
            ("/volume1/Photos", 2222, "ann on nas.example:2222"),
            (kept.Folder, kept.Port, step.Grant.Account)
        );
        Assert.AreEqual("That address is a file's, not a folder's.", file.Message);
        Assert.AreEqual("The server has no folder at that address.", missing.Message);
    }

    [TestMethod]
    [DataRow("address", "nas example", "Type the server's name or address")]
    [DataRow("name", " ", "Type the user name.")]
    [DataRow("password", "", "Type the password.")]
    public async Task WhatIsMissingIsSaidBeforeAnyCall(string field, string value, string message)
    {
        var start = Start(hostKey: FakeSftp.Shown);
        start = start with { Fields = new Dictionary<string, string>(start.Fields) { [field] = value } };

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(start, Token)
        );

        Assert.StartsWith(message, refused.Message);
        Assert.IsEmpty(_sftp.Connects);
    }

    [TestMethod]
    public async Task AKeyChangedLaterEndsTheSignIn()
    {
        await using var storage = _provider.Open(FakeSftp.Credentials(), "", new ConnectionOptions());
        _sftp.ServerFingerprint = "aNewKeyAfterAReinstall";

        var ended = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ListAsync("", null, Token));

        Assert.AreEqual((RemoteErrorKind.CredentialsEnded, SftpHostKeys.Changed), (ended.Kind, ended.Message));
    }

    [TestMethod]
    public async Task OneSessionServesEveryCallOfAStorageAndTheServersOptionsReachIt()
    {
        _sftp.Server.File($"{FakeFileServer.HomeFolder}/a.txt", "a");
        var options = new ConnectionOptions { AllowPrivateAddresses = true };

        await using (var storage = _provider.Open(FakeSftp.Credentials(), "", options))
        {
            await storage.ListAsync("", null, Token);
            await storage.GetAsync("a.txt", Token);
        }

        Assert.HasCount(1, _sftp.Connects);
        // Kept open for the next request (SftpRecoveryTests).
        Assert.AreEqual((0, true), (_sftp.Server.Disposed, _sftp.Options!.AllowPrivateAddresses));
    }

    [TestMethod]
    public async Task UnreadableCredentialsEndTheSignIn()
    {
        var ended = Assert.ThrowsExactly<RemoteStorageException>(() =>
            _provider.Open("{not json", "", new ConnectionOptions())
        );

        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, ended.Kind);
        await Task.CompletedTask;
    }

    [TestMethod]
    public void BothWaysAreOfferedWithNothingToSetUp()
    {
        var methods = _provider.SignInMethods(new ConnectionOptions());

        CollectionAssert.AreEqual(new[] { SignInKind.Password, SignInKind.Key }, methods.Select(m => m.Kind).ToArray());
        Assert.IsTrue(methods.All(m => m.Fields[^1].Id == "hostKey"));
        Assert.IsTrue(_provider.Capabilities is { ServerSideMove: true, ServerSideCopy: false, OwnTrash: false });
    }

    private static SignInStart Start(
        string address = "nas.example",
        string password = FakeSftp.Password,
        string? hostKey = null
    ) =>
        new(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            Fields(("address", address), ("password", password), ("hostKey", hostKey ?? ""))
        );

    private static Dictionary<string, string> Fields(params (string Id, string Value)[] fields)
    {
        var all = new Dictionary<string, string> { ["address"] = "nas.example", ["name"] = FakeSftp.Name };
        foreach (var (id, value) in fields)
            all[id] = value;
        return all;
    }
}
