using System.Text.Json;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// <see cref="NextcloudProvider"/>'s sign-in against <see cref="FakeWebDav.Nextcloud"/>: the server's address found
/// from any of its addresses, the account's id asked (not the login name), its files' WebDAV address kept, and what
/// is refused saying why. No test calls a real server (<see cref="NextcloudLiveTests"/> does, by hand).
/// </summary>
[TestClass]
public sealed class NextcloudProviderTests
{
    private readonly FakeWebDav _cloud = FakeWebDav.Nextcloud();
    private string _spools = null!;
    private NextcloudProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new NextcloudProvider(new OutboundPolicy(() => _cloud), new SpooledUploads(_spools));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _cloud.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task ASignInFindsTheAccountsIdAndKeepsItsFilesAddress()
    {
        var method = _provider.SignInMethods(new ConnectionOptions()).Single();

        var grant = (await _provider.BeginSignInAsync(Start(FakeWebDav.NextcloudServer), Token)).Grant!;

        Assert.AreEqual(SignInKind.Password, method.Kind);
        Assert.AreEqual("App password", method.Fields[2].Label);
        Assert.AreEqual("Ann Kay on nas.example", grant.Account);
        Assert.AreEqual($"{FakeWebDav.NextcloudUser}@{FakeWebDav.NextcloudServer}", grant.AccountId);
        var kept = JsonDocument.Parse(grant.Credentials).RootElement;
        Assert.AreEqual(
            "https://nas.example/cloud/remote.php/dav/files/Ann%20K/",
            kept.GetProperty("address").GetString()
        );
        Assert.AreEqual(FakeWebDav.NextcloudServer, kept.GetProperty("server").GetString());
        Assert.AreEqual(FakeWebDav.Name, kept.GetProperty("name").GetString());
        var (ocs, _) = _cloud.Requests[0];
        Assert.AreEqual("true", ocs.Headers.GetValues("OCS-APIRequest").Single());
        Assert.AreEqual("0", _cloud.Sent("PROPFIND").Single().Request.Headers.GetValues("Depth").Single());
    }

    [TestMethod]
    [DataRow("https://nas.example/cloud")]
    [DataRow("https://nas.example/cloud/apps/files/?dir=/Photos&fileid=12")]
    [DataRow("https://nas.example/cloud/index.php/apps/files/#top")]
    [DataRow("https://nas.example/cloud/remote.php/dav/files/Ann%20K/Photos")]
    [DataRow("https://nas.example/cloud/remote.php/webdav/")]
    public async Task TheServerIsFoundFromAnyOfItsAddresses(string address)
    {
        var grant = (await _provider.BeginSignInAsync(Start(address), Token)).Grant!;

        Assert.AreEqual($"{FakeWebDav.NextcloudUser}@{FakeWebDav.NextcloudServer}", grant.AccountId);
    }

    [TestMethod]
    public async Task AWrongPasswordOrAnotherServerIsRefusedSayingWhy()
    {
        var password = await RefusedAsync(Start(FakeWebDav.NextcloudServer, password: "wrong"));
        var other = await RefusedAsync(Start("https://nas.example/elsewhere/"));

        Assert.AreEqual(
            "The server refused the name or password (with two-step sign-in, use an app password).",
            password.Message
        );
        Assert.AreEqual("No Nextcloud answered at that address.", other.Message);
    }

    [TestMethod]
    [DataRow("http://nas.example/cloud/")]
    [DataRow("nas.example/cloud/")]
    [DataRow("https://ann:secret@nas.example/cloud/")]
    public async Task AnAddressThatIsNotAPlainHttpsOneIsRefusedBeforeAnyCall(string address)
    {
        var refused = await RefusedAsync(Start(address));

        StringAssert.StartsWith(refused.Message, "The address must be the Nextcloud's full address");
        await RefusedAsync(Start(FakeWebDav.NextcloudServer, name: "ann:x"));
        await RefusedAsync(Start(FakeWebDav.NextcloudServer, password: ""));
        Assert.IsEmpty(_cloud.Requests);
    }

    [TestMethod]
    public async Task CredentialsWithoutTheServerAreAskedAgain()
    {
        var ended = Assert.ThrowsExactly<RemoteStorageException>(() =>
            _provider.Open(FakeWebDav.Credentials(), "", new ConnectionOptions())
        );
        var test = await _provider.TestAsync(new ConnectionOptions(), Token);

        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, ended.Kind);
        Assert.IsTrue(test.Ok);
        Assert.IsTrue(_provider.Capabilities is { OwnTrash: true, Thumbnails: true, ReadOnlyItems: true });
        Assert.IsTrue(_provider.Capabilities is { UploadsInParts: true, ChangeCursor: false, ContentHash: null });
    }

    private async Task<RemoteStorageException> RefusedAsync(SignInStart start)
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(start, Token)
        );
        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        return refused;
    }

    private static SignInStart Start(string address, string name = FakeWebDav.Name, string? password = null) =>
        new(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            new Dictionary<string, string>
            {
                ["address"] = address,
                ["name"] = name,
                ["password"] = password ?? FakeWebDav.Password,
            }
        );
}
