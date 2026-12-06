using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Client.Tests.Infrastructure;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Client.Tests.FileStores;

/// <summary>
/// <see cref="FileStoreContract"/> on a WebDAV connection to SFE's own network drive (agents/docs/features/
/// webdav-server.md): the server's WebDAV client (<see cref="WebDavProvider"/>) lists, reads, writes, renames, moves,
/// copies and deletes the files of a folder of the same server's space through <c>/dav/{slug}/Store/</c>, signing in
/// with the administrator's name and access token.
/// </summary>
[TestClass]
public sealed class SfeDriveStoreTests : FileStoreContract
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
        var spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _spoolFolders.Add(spools);
        TokenServer? started = null;
        // The provider calls the server it belongs to, which exists only once started.
        var provider = new WebDavProvider(
            new OutboundPolicy(() => started!.Factory.Server.CreateHandler()),
            new SpooledUploads(spools)
        );
        var server = await TokenServer.StartAsync(
            cancellationToken,
            settings => settings["Sfe:WebDav:Enabled"] = "true",
            provider
        );
        started = server;
        Seed(server.Library);
        var accounts = server.Factory.Services.GetRequiredService<AccessService>();
        var slug = (await accounts.GetTenantsAsync(cancellationToken)).Single().Slug;
        var credentials = JsonSerializer.Serialize(
            new
            {
                address = $"https://localhost/dav/{slug}/Store/",
                name = ApiClients.AdminName,
                password = server.Token,
            }
        );
        var id = await server.ConnectAsync(
            "drive",
            ConnectionLevel.Account,
            cancellationToken,
            WebDavProvider.WebDavKind,
            credentials: credentials
        );
        return new StoreWorld(server, client => client.Connections[id].Files);
    }

    private static void Seed(TestLibrary library)
    {
        var shelf = library.FullPath($"Store/{StoreWorld.Shelf}");
        Directory.CreateDirectory(Path.Combine(shelf, "Trips"));
        File.WriteAllText(Path.Combine(shelf, "a.mp4"), StoreWorld.AContent);
        File.WriteAllText(Path.Combine(shelf, "b.jpg"), StoreWorld.BContent);
    }
}
