using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.Indexing;
using Otools.Net.Sfe.Core.Connections.Indexing.Syncing;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// A Google Drive connection's index following Drive's changes (<see cref="ConnectionIndexer"/> over
/// <see cref="GoogleDriveStorage"/> and <see cref="FakeGoogleDrive"/>): Drive tells a folder renamed, moved or trashed
/// as the folder alone, by id, so the index moves or drops what it holds; a folder moved in from elsewhere is listed.
/// </summary>
[TestClass]
public sealed class GoogleDriveIndexTests
{
    private const int Id = 9;

    private readonly FakeGoogleDrive _google = new();
    private TestLibrary _library = null!;
    private CoreServices _services = null!;
    private string _secretsFolder = null!;
    private IRemoteStorage _storage = null!;
    private string _photos = null!;
    private string _trips = null!;
    private string _outside = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library);
        _secretsFolder = Path.Combine(Path.GetTempPath(), $"sfe-secrets-{Guid.NewGuid():N}");
        var secrets = new ProviderSecrets(_secretsFolder);
        secrets.Set(GoogleDriveProvider.GoogleDriveKind, FakeGoogleDrive.ClientSecret);
        var provider = new GoogleDriveProvider(new OutboundPolicy(() => _google), secrets);
        var library = _google.Folder("root", "Library");
        _photos = _google.Folder(library, "Photos");
        _trips = _google.Folder(_photos, "Trips");
        _google.File(_trips, "Beach.jpg", "beach", "image/jpeg");
        _google.File(_photos, "a.txt", "a");
        _outside = _google.Folder("root", "Outside");
        var options = new ConnectionOptions();
        options.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientId", FakeGoogleDrive.ClientId);
        _storage = provider.Open(FakeGoogleDrive.RefreshToken, "My Drive/Library", options);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _storage.DisposeAsync();
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _library.Dispose();
        _google.Dispose();
        if (Directory.Exists(_secretsFolder))
            Directory.Delete(_secretsFolder, true);
    }

    [TestMethod]
    public async Task AFolderRenamedAtGoogleTakesWhatItHoldsWithItsTags()
    {
        var first = await SyncAsync();
        var beach = await TagAsync("Photos/Trips/Beach.jpg");

        _google.Rename(_photos, "Pictures");
        var second = await SyncAsync();

        Assert.IsTrue(first.Listed);
        Assert.IsFalse(second.Listed, "Followed by the changes, not listed again.");
        var moved = await FileAsync("Pictures/Trips/Beach.jpg");
        Assert.AreEqual((beach, "Pictures/Trips/Beach.jpg"), (moved.Id, moved.DisplayPath));
        Assert.IsNotNull(await FindAsync("Pictures/a.txt"));
        Assert.IsNull(await FindAsync("Photos/Trips/Beach.jpg"));
        await using var db = Db();
        Assert.AreEqual(1, await db.RemoteFileTags.CountAsync(Token));
        Assert.IsFalse(await db.RemoteDirectories.AnyAsync(d => d.FullName.StartsWith("Photos"), Token));
    }

    [TestMethod]
    public async Task AFolderTrashedGoesWithWhatItHeldAndOneMovedInIsListed()
    {
        _google.File(_outside, "Kept.txt", "kept");
        await SyncAsync();

        _google.Trash(_trips);
        _google.MoveTo(_outside, _photos);
        var source = new RecordingIndexSource(_storage);
        var result = await SyncAsync(source);

        Assert.IsFalse(result.Listed);
        Assert.IsNull(await FindAsync("Photos/Trips/Beach.jpg"));
        Assert.IsNotNull(await FindAsync("Photos/Outside/Kept.txt"), "Drive told the folder only: it was listed.");
        CollectionAssert.Contains(source.Calls, "list Photos/Outside @");
        await using var db = Db();
        Assert.IsFalse(await db.RemoteDirectories.AnyAsync(d => d.Pending, Token));
        Assert.IsTrue(await db.RemoteDirectories.AnyAsync(d => d.FullName == "Photos/Outside" && d.Listed, Token));
    }

    [TestMethod]
    public async Task AFileMovedOutOfTheRootFolderLeavesTheIndex()
    {
        await SyncAsync();

        _google.MoveTo(_google.IdOf(_photos, "a.txt"), _outside);
        await SyncAsync();

        Assert.IsNull(await FindAsync("Photos/a.txt"));
        Assert.IsNotNull(await FindAsync("Photos/Trips/Beach.jpg"));
    }

    private Task<ConnectionIndexResult> SyncAsync(RecordingIndexSource? source = null)
    {
        var capabilities = new GoogleDriveProvider(new OutboundPolicy(() => _google), null!).Capabilities;
        var target = new ConnectionIndexTarget(Id, "My Drive/Library", "account", capabilities, false);
        return _services
            .Get<ConnectionIndexer>()
            .SyncAsync(target, source ?? new RecordingIndexSource(_storage), new(), Token);
    }

    private SfeDbContext Db() => _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContext();

    private async Task<RemoteFile?> FindAsync(string key)
    {
        await using var db = Db();
        return await db.RemoteFiles.AsNoTracking().FirstOrDefaultAsync(f => f.FullName == key && !f.Removed, Token);
    }

    private async Task<RemoteFile> FileAsync(string key) =>
        await FindAsync(key) ?? throw new AssertFailedException($"No row for {key}.");

    private async Task<long> TagAsync(string key)
    {
        var row = await FileAsync(key);
        await using var db = Db();
        db.RemoteFileTags.Add(new RemoteFileTag { FileId = row.Id, TagId = BuiltInTags.Favorite });
        await db.SaveChangesAsync(Token);
        return row.Id;
    }
}
