using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on a WebDAV connection, the server's own provider over <see cref="FakeWebDav"/>
/// (no test calls a real server), and what WebDAV's capabilities say: no trash, uploads of any part size.
/// </summary>
[TestClass]
public sealed class WebDavStoreTests : FileStoreContract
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
        var dav = new FakeWebDav();
        dav.Folder(StoreWorld.Shelf);
        dav.Folder($"{StoreWorld.Shelf}/Trips");
        dav.File($"{StoreWorld.Shelf}/a.mp4", StoreWorld.AContent);
        dav.File($"{StoreWorld.Shelf}/b.jpg", StoreWorld.BContent);

        var spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _spoolFolders.Add(spools);
        var provider = new WebDavProvider(new OutboundPolicy(() => dav), new SpooledUploads(spools));
        var server = await TokenServer.StartAsync(cancellationToken, provider: provider);
        var id = await server.ConnectAsync(
            FakeWebDav.Name,
            ConnectionLevel.Account,
            cancellationToken,
            WebDavProvider.WebDavKind,
            credentials: FakeWebDav.Credentials()
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsWebDavsCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: false, ContentHash: null, MaxUploadPart: null });
    }
}
