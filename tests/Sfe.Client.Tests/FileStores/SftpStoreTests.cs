using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on an SFTP connection, the server's own provider over <see cref="FakeSftp"/> (no
/// test calls a real server), and what SFTP's capabilities say: no trash, no copies, uploads of any part size.
/// </summary>
[TestClass]
public sealed class SftpStoreTests : FileStoreContract
{
    protected override async Task<StoreWorld> StartAsync(CancellationToken cancellationToken)
    {
        var sftp = new FakeSftp();
        var home = FakeFileServer.HomeFolder;
        sftp.Server.Folder($"{home}/{StoreWorld.Shelf}/Trips");
        sftp.Server.File($"{home}/{StoreWorld.Shelf}/a.mp4", StoreWorld.AContent);
        sftp.Server.File($"{home}/{StoreWorld.Shelf}/b.jpg", StoreWorld.BContent);

        var server = await TokenServer.StartAsync(cancellationToken, provider: new SftpProvider(sftp));
        var id = await server.ConnectAsync(
            FakeSftp.Name,
            ConnectionLevel.Account,
            cancellationToken,
            SftpProvider.SftpKind,
            credentials: FakeSftp.Credentials()
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsSftpsCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: false, ContentHash: null, MaxUploadPart: null });
        Assert.IsTrue(capabilities is { ConflictQuestions: true, FolderMerge: true }, "Copies are transfer jobs");
    }
}
