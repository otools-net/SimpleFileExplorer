using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on a Google Drive connection rooted at My Drive, the server's own provider over
/// <see cref="FakeGoogleDrive"/> (no test calls Google), and what Drive's capabilities say.
/// </summary>
[TestClass]
public sealed class GoogleDriveStoreTests : FileStoreContract
{
    private readonly List<string> _secretFolders = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var folder in _secretFolders.Where(Directory.Exists))
            Directory.Delete(folder, true);
    }

    protected override async Task<StoreWorld> StartAsync(CancellationToken cancellationToken)
    {
        var google = new FakeGoogleDrive();
        var shelf = google.Folder("root", StoreWorld.Shelf);
        google.Folder(shelf, "Trips");
        google.File(shelf, "a.mp4", StoreWorld.AContent);
        google.File(shelf, "b.jpg", StoreWorld.BContent);

        // The secret comes from the configuration: the folder of typed secrets stays empty.
        var secrets = Path.Combine(Path.GetTempPath(), $"sfe-secrets-{Guid.NewGuid():N}");
        _secretFolders.Add(secrets);
        var provider = new GoogleDriveProvider(new OutboundPolicy(() => google), new ProviderSecrets(secrets));
        var server = await TokenServer.StartAsync(
            cancellationToken,
            settings =>
            {
                settings["Sfe:Connections:google-drive:ClientId"] = FakeGoogleDrive.ClientId;
                settings["Sfe:Connections:google-drive:ClientSecret"] = FakeGoogleDrive.ClientSecret;
            },
            provider
        );
        var id = await server.ConnectAsync(
            FakeGoogleDrive.RefreshToken,
            ConnectionLevel.Account,
            cancellationToken,
            GoogleDriveProvider.GoogleDriveKind,
            "My Drive"
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    [TestMethod]
    public async Task TheConnectionTellsDrivesCapabilities()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { Trash: false, OwnTrash: true });
        Assert.AreEqual(("md5", 16L * 1024 * 1024), (capabilities.ContentHash, capabilities.MaxUploadPart));
    }
}
