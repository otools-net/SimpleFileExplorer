using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.Ftp;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on an FTP connection, the server's own provider over <see cref="FakeFtp"/> (no test
/// calls a real server), and what FTP's capabilities say: no trash, copies by transfer jobs, uploads of any part size,
/// no space told.
/// </summary>
[TestClass]
public sealed class FtpStoreTests : FileStoreContract
{
    protected override async Task<StoreWorld> StartAsync(CancellationToken cancellationToken)
    {
        var ftp = new FakeFtp();
        var home = FakeFileServer.HomeFolder;
        ftp.Server.Folder($"{home}/{StoreWorld.Shelf}/Trips");
        ftp.Server.File($"{home}/{StoreWorld.Shelf}/a.mp4", StoreWorld.AContent);
        ftp.Server.File($"{home}/{StoreWorld.Shelf}/b.jpg", StoreWorld.BContent);

        var server = await TokenServer.StartAsync(cancellationToken, provider: new FtpProvider(ftp));
        var id = await server.ConnectAsync(
            FakeFtp.Name,
            ConnectionLevel.Account,
            cancellationToken,
            FtpProvider.FtpKind,
            credentials: FakeFtp.Credentials()
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsFtpsCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: false, ContentHash: null, MaxUploadPart: null });
        Assert.IsTrue(capabilities is { ConflictQuestions: true, FolderMerge: true }, "Copies are transfer jobs");
    }
}
