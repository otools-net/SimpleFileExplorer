using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on a Nextcloud connection, the server's own provider over
/// <see cref="FakeWebDav.Nextcloud"/> (no test calls a real server), and what Nextcloud's capabilities say: its own
/// trash, uploads of any part size.
/// </summary>
[TestClass]
public sealed class NextcloudStoreTests : FileStoreContract
{
    private readonly List<string> _spoolFolders = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var folder in _spoolFolders.Where(Directory.Exists))
            Directory.Delete(folder, true);
    }

    protected override async Task<StoreWorld> StartAsync(CancellationToken cancellationToken)
    {
        var cloud = FakeWebDav.Nextcloud();
        cloud.Folder(StoreWorld.Shelf);
        cloud.Folder($"{StoreWorld.Shelf}/Trips");
        cloud.File($"{StoreWorld.Shelf}/a.mp4", StoreWorld.AContent);
        cloud.File($"{StoreWorld.Shelf}/b.jpg", StoreWorld.BContent);

        var spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _spoolFolders.Add(spools);
        var provider = new NextcloudProvider(new OutboundPolicy(() => cloud), new SpooledUploads(spools));
        var server = await TokenServer.StartAsync(cancellationToken, provider: provider);
        var id = await server.ConnectAsync(
            FakeWebDav.Name,
            ConnectionLevel.Account,
            cancellationToken,
            NextcloudProvider.NextcloudKind,
            credentials: FakeWebDav.NextcloudCredentials()
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsNextcloudsCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: true, ContentHash: null, MaxUploadPart: null });
    }
}
