using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// SFE's own WebDAV client (<see cref="WebDavProvider"/>, the connections' provider) reads a space through SFE's
/// network drive, as it reads any WebDAV server: it signs in with the account's name and a token, lists, finds,
/// reads whole and in part, and asks the space left.
/// </summary>
[TestClass]
public sealed class DavClientTests : DavTestBase
{
    private string _spools = null!;

    [TestInitialize]
    public void InitializeSpools() => _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");

    [TestCleanup]
    public void CleanupSpools()
    {
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task SfesWebDavClientReadsASpaceThroughTheNetworkDrive()
    {
        var world = await WorldAsync(Factory());
        var provider = new WebDavProvider(
            new OutboundPolicy(() => world.Factory.Server.CreateHandler()),
            new SpooledUploads(_spools)
        );
        var start = new SignInStart(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            new Dictionary<string, string>
            {
                ["address"] = $"https://localhost{world.At()}",
                ["name"] = ApiClients.AdminName,
                ["password"] = world.Secret,
            }
        );
        var credentials = (await provider.BeginSignInAsync(start, Token)).Grant!.Credentials;
        await using var storage = provider.Open(credentials, "", new ConnectionOptions());
        var bytes = await File.ReadAllBytesAsync(Library.FullPath("RFile2"), Token);

        var top = (await storage.ListAsync("", null, Token)).Items;
        var child = (await storage.ListAsync("ChildDir", null, Token)).Items.Select(i => i.Name).Order().ToArray();
        var file = await storage.GetAsync("RFile2", Token);
        var missing = await storage.GetAsync("none.txt", Token);
        await using var part = await storage.OpenReadAsync("RFile2", new RemoteRange(10, 19), Token);
        using var read = new MemoryStream();
        await part.Stream.CopyToAsync(read, Token);
        var space = await storage.SpaceAsync(Token);

        Assert.IsTrue(top.Single(i => i.Name == "ChildDir").IsFolder);
        Assert.AreEqual((long?)bytes.Length, top.Single(i => i.Name == "RFile2").Size);
        CollectionAssert.AreEqual(new[] { "AFile1.txt", "AFile2" }, child);
        Assert.AreEqual(("RFile2", (long?)bytes.Length, false), (file!.Path, file.Size, file.IsFolder));
        Assert.IsNotNull(file.Modified);
        Assert.IsNull(missing);
        CollectionAssert.AreEqual(bytes[10..20], read.ToArray());
        Assert.IsTrue(space is null || space.Used > 0, $"{space}");
    }

    [TestMethod]
    public async Task SfesWebDavClientIsRefusedTheAccountsPassword()
    {
        var world = await WorldAsync(Factory());
        var provider = new WebDavProvider(
            new OutboundPolicy(() => world.Factory.Server.CreateHandler()),
            new SpooledUploads(_spools)
        );
        var start = new SignInStart(
            SignInKind.Password,
            new ConnectionOptions(),
            null,
            "state",
            new Dictionary<string, string>
            {
                ["address"] = $"https://localhost{world.At()}",
                ["name"] = ApiClients.AdminName,
                ["password"] = ApiClients.AdminPassword,
            }
        );

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            provider.BeginSignInAsync(start, Token)
        );

        StringAssert.StartsWith(refused.Message, "The server refused the name or password");
    }
}
