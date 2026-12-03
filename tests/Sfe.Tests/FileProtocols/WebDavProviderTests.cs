using System.Text.Json;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="WebDavProvider"/>'s sign-in against <see cref="FakeWebDav"/>: the address, name and password checked
/// with the server, what is kept, what is refused before any call, and the addresses the server never calls.
/// </summary>
[TestClass]
public sealed class WebDavProviderTests
{
    private readonly FakeWebDav _dav = new();
    private string _spools = null!;
    private WebDavProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new WebDavProvider(new OutboundPolicy(() => _dav), new SpooledUploads(_spools));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _dav.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task ASignInIsCheckedWithTheServerAndKeepsTheAddressNameAndPassword()
    {
        var methods = _provider.SignInMethods(new ConnectionOptions());

        var step = await _provider.BeginSignInAsync(Start(FakeWebDav.Address), Token);

        Assert.AreEqual(SignInKind.Password, methods.Single().Kind);
        CollectionAssert.AreEqual(
            new[] { "address", "name", "password" },
            methods.Single().Fields.Select(f => f.Id).ToArray()
        );
        Assert.AreEqual(SignInFieldType.Secret, methods.Single().Fields[2].Type);
        var grant = step.Grant!;
        Assert.AreEqual("ann on nas.example", grant.Account);
        Assert.AreEqual($"ann@{FakeWebDav.Address}", grant.AccountId);
        var kept = JsonDocument.Parse(grant.Credentials).RootElement;
        Assert.AreEqual(FakeWebDav.Address, kept.GetProperty("address").GetString());
        Assert.AreEqual(FakeWebDav.Password, kept.GetProperty("password").GetString());
        var (request, _) = _dav.Sent("PROPFIND").Single();
        Assert.AreEqual("0", request.Headers.GetValues("Depth").Single());
    }

    [TestMethod]
    public async Task AWrongPasswordOrAddressIsRefusedSayingWhy()
    {
        _dav.File("notes.txt", "x");

        var password = await RefusedAsync(Start(FakeWebDav.Address, password: "wrong"));
        var missing = await RefusedAsync(Start(FakeWebDav.Address + "Nowhere/"));
        var file = await RefusedAsync(Start(FakeWebDav.Address + "notes.txt"));

        Assert.AreEqual("The server refused the name or password.", password.Message);
        Assert.AreEqual("The server has no folder at that address.", missing.Message);
        Assert.AreEqual("That address is a file's, not a folder's.", file.Message);
    }

    [TestMethod]
    [DataRow("http://nas.example/remote/dav/")]
    [DataRow("nas.example/remote/dav/")]
    [DataRow("https://ann:secret@nas.example/remote/dav/")]
    [DataRow("https://nas.example/remote/dav/?folder=a")]
    [DataRow("ftp://nas.example/")]
    public async Task AnAddressThatIsNotAPlainHttpsOneIsRefusedBeforeAnyCall(string address)
    {
        var refused = await RefusedAsync(Start(address));

        StringAssert.StartsWith(refused.Message, "The address must be a folder's full address");
        Assert.IsEmpty(_dav.Requests);
    }

    [TestMethod]
    public async Task ANameAndAPasswordAreAsked()
    {
        await RefusedAsync(Start(FakeWebDav.Address, name: " "));
        await RefusedAsync(Start(FakeWebDav.Address, name: "ann:x"));
        await RefusedAsync(Start(FakeWebDav.Address, password: ""));

        Assert.IsEmpty(_dav.Requests);
    }

    [TestMethod]
    public async Task AnAddressOnThisComputerIsNotCalledUnlessAllowed()
    {
        var provider = new WebDavProvider(new OutboundPolicy(), new SpooledUploads(_spools));

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            provider.BeginSignInAsync(Start("https://127.0.0.1/dav/"), Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        StringAssert.Contains(refused.Message, "this computer or its network");
        Assert.IsTrue(WebDavProvider.RuleOf(new ConnectionOptions { AllowPrivateAddresses = true }).PrivateAddresses);
        Assert.IsEmpty(WebDavProvider.RuleOf(new ConnectionOptions()).Hosts);
    }

    [TestMethod]
    public async Task WhatIsKeptOpensTheFilesAndUnreadableCredentialsEndTheSignIn()
    {
        _dav.Folder("Photos");
        var grant = (await _provider.BeginSignInAsync(Start(FakeWebDav.Address), Token)).Grant!;

        await using var storage = _provider.Open(grant.Credentials, "", new ConnectionOptions());
        var ended = Assert.ThrowsExactly<RemoteStorageException>(() =>
            _provider.Open("not json", "", new ConnectionOptions())
        );

        Assert.AreEqual("Photos", (await storage.ListAsync("", null, Token)).Items.Single().Name);
        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, ended.Kind);
    }

    [TestMethod]
    public async Task NothingIsSetUpOnTheServerAndTheCapabilitiesSayWhatWebDavDoes()
    {
        var test = await _provider.TestAsync(new ConnectionOptions(), Token);
        var capabilities = _provider.Capabilities;

        Assert.IsTrue(test.Ok);
        Assert.IsNull(((IConnectionProvider)_provider).App);
        Assert.IsTrue(capabilities is { RangedReads: true, UploadsInParts: true, MaxUploadPart: null });
        Assert.IsTrue(capabilities is { ServerSideCopy: true, ServerSideMove: true, FolderDates: true });
        Assert.IsTrue(capabilities is { OwnTrash: false, Thumbnails: false, ChangeCursor: false, ContentHash: null });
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
