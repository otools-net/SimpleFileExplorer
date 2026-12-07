using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on an S3 connection, the server's own provider over <see cref="FakeS3"/> (no test
/// calls a real service), and what S3's capabilities say: no trash, uploads of any part size, copies and moves.
/// </summary>
[TestClass]
public sealed class S3StoreTests : FileStoreContract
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
        var s3 = new FakeS3()
            .Folder($"{StoreWorld.Shelf}/Trips")
            .File($"{StoreWorld.Shelf}/a.mp4", StoreWorld.AContent)
            .File($"{StoreWorld.Shelf}/b.jpg", StoreWorld.BContent);

        var spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _spoolFolders.Add(spools);
        var provider = new S3Provider(new OutboundPolicy(() => s3), new SpooledUploads(spools), TimeProvider.System);
        var server = await TokenServer.StartAsync(cancellationToken, provider: provider);
        var id = await server.ConnectAsync(
            FakeS3.Bucket,
            ConnectionLevel.Account,
            cancellationToken,
            S3Provider.S3Kind,
            credentials: FakeS3.Credentials()
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsS3sCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: false, ContentHash: null, MaxUploadPart: null });
    }
}
