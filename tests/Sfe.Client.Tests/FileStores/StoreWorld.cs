using Otools.Net.Sfe.Client.Tests.Infrastructure;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// A server and one of its file stores, seeded for <see cref="FileStoreContract"/>: <c>Shelf/a.mp4</c>
/// (<c>0123456789</c>), <c>Shelf/b.jpg</c> (<c>picture b</c>) and an empty <c>Shelf/Trips</c>.
/// </summary>
public sealed class StoreWorld : IDisposable
{
    /// <summary>The seed's folder.</summary>
    public const string Shelf = "Shelf";

    /// <summary>The content of <c>Shelf/a.mp4</c>.</summary>
    public const string AContent = "0123456789";

    /// <summary>The content of <c>Shelf/b.jpg</c>.</summary>
    public const string BContent = "picture b";

    public StoreWorld(TokenServer server, Func<SfeClient, ISfeFileStore> store)
    {
        Server = server;
        Client = server.CreateClient();
        Store = store(Client);
    }

    /// <summary>The server, with the administrator's token.</summary>
    public TokenServer Server { get; }

    /// <summary>The library's client of the server.</summary>
    public SfeClient Client { get; }

    /// <summary>The store under test.</summary>
    public ISfeFileStore Store { get; }

    public void Dispose()
    {
        Client.Dispose();
        Server.Dispose();
    }
}
