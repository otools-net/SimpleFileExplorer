using Otools.Net.Sfe.Client.Tests.Infrastructure;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary><see cref="FileStoreContract"/> on the library's files (<see cref="SfeClient.Files"/>).</summary>
[TestClass]
public sealed class LibraryStoreTests : FileStoreContract
{
    protected override async Task<StoreWorld> StartAsync(CancellationToken cancellationToken)
    {
        var server = await TokenServer.StartAsync(cancellationToken);
        var library = server.Library;
        Directory.CreateDirectory(library.FullPath("Shelf/Trips"));
        await File.WriteAllTextAsync(library.FullPath("Shelf/a.mp4"), StoreWorld.AContent, cancellationToken);
        await File.WriteAllTextAsync(library.FullPath("Shelf/b.jpg"), StoreWorld.BContent, cancellationToken);
        return new StoreWorld(server, client => client.Files);
    }

    [TestMethod]
    public async Task TheLibraryIsNoConnectionAndCanDoEverything()
    {
        using var world = await StartAsync(Token);

        var capabilities = await world.Store.GetCapabilitiesAsync(Token);

        Assert.IsNull(world.Store.ConnectionId);
        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { ConflictQuestions: true, FolderMerge: true, Trash: true, OwnTrash: false });
    }
}
