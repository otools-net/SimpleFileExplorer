using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on a connection of the <c>FakeProvider</c>
/// (<see cref="SfeConnection.Files"/>), and what a store says it can't do.
/// </summary>
[TestClass]
public sealed class FakeConnectionStoreTests : FileStoreContract
{
    protected override Task<StoreWorld> StartAsync(CancellationToken cancellationToken) =>
        StartAsync(null, cancellationToken);

    [TestMethod]
    public async Task TheConnectionTellsItsProvidersCapabilities()
    {
        using var world = await StartAsync(Token);
        var store = world.Store;

        var capabilities = await store.GetCapabilitiesAsync(Token);

        Assert.IsNotNull(store.ConnectionId);
        Assert.IsTrue(capabilities is { RangedReads: true, Uploads: true, Moves: true, Copies: true });
        Assert.IsTrue(capabilities is { ConflictQuestions: false, FolderMerge: false, Trash: false, OwnTrash: true });
        Assert.AreEqual(("fake", 4L * 1024 * 1024), (capabilities.ContentHash, capabilities.MaxUploadPart));
    }

    [TestMethod]
    public async Task AMoveIsAJobOfTheConnectionWithNoJobOnTheServer()
    {
        using var world = await StartAsync(Token);

        var job = await world.Store.MoveAsync(["Shelf/a.mp4"], "Shelf/Trips", cancellationToken: Token);

        Assert.AreEqual((0, true), (job.Id, job.Status.IsFinished));
        Assert.AreEqual(
            (world.Store.ConnectionId, world.Store.ConnectionId),
            (job.Status.FromConnection, job.Status.ToConnection)
        );
        Assert.AreEqual(SfeJobState.Completed, (await job.RefreshAsync(Token)).State);
        await job.CancelAsync(Token);
        await Assert.ThrowsExactlyAsync<SfeNotFoundException>(() => job.RetryAsync(Token));
    }

    [TestMethod]
    public async Task WhatTheProviderCantDoIsRefusedBeforeTheCall()
    {
        using var world = await StartAsync(
            capabilities =>
                capabilities with
                {
                    RangedReads = false,
                    UploadsInParts = false,
                    ServerSideMove = false,
                    ServerSideCopy = false,
                },
            Token
        );
        var store = world.Store;
        using var content = new MemoryStream([1]);

        var capabilities = await store.GetCapabilitiesAsync(Token);

        Assert.IsTrue(capabilities is { RangedReads: false, Uploads: false, Moves: false, Copies: false });
        await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() => store.OpenReadAsync("Shelf/a.mp4", 1, Token));
        await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
            store.UploadAsync("Shelf/c.txt", content, cancellationToken: Token)
        );
        await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
            store.MoveAsync(["Shelf/a.mp4"], "Shelf/Trips", cancellationToken: Token)
        );
        await Assert.ThrowsExactlyAsync<SfeNotSupportedException>(() =>
            store.CopyAsync(["Shelf/a.mp4"], "Shelf/Trips", cancellationToken: Token)
        );
    }

    private static async Task<StoreWorld> StartAsync(
        Func<ProviderCapabilities, ProviderCapabilities>? capabilities,
        CancellationToken cancellationToken
    )
    {
        var provider = new FakeProvider();
        if (capabilities is not null)
            provider.Capabilities = capabilities(provider.Capabilities);
        provider
            .Account("acct")
            .WithFolder("Shelf/Trips")
            .WithFile("Shelf/a.mp4", StoreWorld.AContent)
            .WithFile("Shelf/b.jpg", StoreWorld.BContent);
        var server = await TokenServer.StartAsync(cancellationToken, provider: provider);
        var id = await server.ConnectAsync("acct", ConnectionLevel.Account, cancellationToken);
        return new StoreWorld(server, client => client.Connections[id].Files);
    }
}
