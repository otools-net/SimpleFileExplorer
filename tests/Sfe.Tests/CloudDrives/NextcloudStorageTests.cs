using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Nextcloud;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.FileProtocols;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// What a Nextcloud connection adds to WebDAV's storage (<see cref="WebDavStorageTests"/>), against
/// <see cref="FakeWebDav.Nextcloud"/>: ids kept across moves, items refused by their permissions, previews, deletes
/// into its trash; a plain WebDAV connection to the same server asks none of it.
/// </summary>
[TestClass]
public sealed class NextcloudStorageTests
{
    private readonly FakeWebDav _cloud = FakeWebDav.Nextcloud();
    private string _spools = null!;
    private NextcloudProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new NextcloudProvider(new OutboundPolicy(() => _cloud), new SpooledUploads(_spools));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _cloud.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task ItemsHaveTheirIdsKeptByMovesAndNewForCopies()
    {
        _cloud.Folder("Trips");
        _cloud.File("Trips/sea.jpg", "sea");
        await using var storage = Open();

        var listed = (await storage.ListAsync("Trips", null, Token)).Items.Single();
        await storage.MoveAsync("Trips", "Journeys", RemoteConflict.Fail, Token);
        var moved = await storage.GetAsync("Journeys/sea.jpg", Token);
        var copy = await storage.CopyAsync("Journeys/sea.jpg", "copy.jpg", RemoteConflict.Fail, Token);

        Assert.AreEqual(_cloud.IdOf("Journeys/sea.jpg"), listed.Id);
        Assert.AreEqual(listed.Id, moved!.Id);
        Assert.IsNotNull(copy.Id);
        Assert.AreNotEqual(listed.Id, copy.Id);
        StringAssert.Contains(_cloud.Sent("PROPFIND").First().Body, "<oc:fileid/><oc:permissions/><nc:has-preview/>");
    }

    [TestMethod]
    public async Task ItemsSharedForViewingOnlyAreReadOnly()
    {
        _cloud.Folder("Shared");
        _cloud.Folder("Mine");
        _cloud.File("Shared/plan.txt", "x");
        _cloud.File("Mine/note.txt", "x");
        _cloud.Permissions["Shared"] = "SGD";
        _cloud.Permissions["Shared/plan.txt"] = "SGD";
        _cloud.Permissions["Mine"] = "RGDNVK";
        await using var storage = Open();

        var top = (await storage.ListAsync("", null, Token)).Items.ToDictionary(i => i.Name);
        var plan = await storage.GetAsync("Shared/plan.txt", Token);
        var note = await storage.GetAsync("Mine/note.txt", Token);

        Assert.IsTrue(top["Shared"].ReadOnly);
        Assert.IsFalse(top["Mine"].ReadOnly, "New folders may be made there (K).");
        Assert.IsTrue(plan!.ReadOnly);
        Assert.IsFalse(note!.ReadOnly);
    }

    [TestMethod]
    public async Task PicturesHavePreviewsAskedByIdOtherFilesNone()
    {
        _cloud.Folder("Photos");
        _cloud.File("Photos/a.jpg", "abc");
        _cloud.File("Photos/notes.bin", "x");
        await using var storage = Open();

        await using var preview = await storage.ThumbnailAsync("Photos/a.jpg", 5000, Token);
        var previews = _cloud.Requests.Count(r => r.Request.RequestUri!.AbsolutePath.EndsWith("/core/preview"));
        var none = await storage.ThumbnailAsync("Photos/notes.bin", 256, Token);
        var folder = await storage.ThumbnailAsync("Photos", 256, Token);
        var missing = await storage.ThumbnailAsync("Photos/gone.jpg", 256, Token);

        Assert.AreEqual("image/png", preview!.ContentType);
        Assert.AreEqual("preview of Photos/a.jpg at 2048", await TextAsync(preview));
        var asked = _cloud.Requests.Single(r => r.Request.RequestUri!.AbsolutePath.EndsWith("/core/preview")).Request;
        Assert.AreEqual(
            $"https://nas.example/cloud/index.php/core/preview?fileId={_cloud.IdOf("Photos/a.jpg")}&x=2048&y=2048&a=1",
            asked.RequestUri!.AbsoluteUri
        );
        Assert.AreEqual("Basic", asked.Headers.Authorization!.Scheme);
        Assert.AreEqual(1, previews);
        Assert.AreEqual(1, _cloud.Requests.Count(r => r.Request.RequestUri!.AbsolutePath.EndsWith("/core/preview")));
        Assert.IsNull(none);
        Assert.IsNull(folder);
        Assert.IsNull(missing);
    }

    [TestMethod]
    public async Task APreviewRefusedIsNoneAndASignInEndedIsSaid()
    {
        _cloud.File("a.jpg", "abc");
        await using var storage = Open();
        _cloud.RefusesPreviews = true;

        var refused = await storage.ThumbnailAsync("a.jpg", 256, Token);
        await using var wrong = _provider.Open(
            FakeWebDav.NextcloudCredentials().Replace(FakeWebDav.Password, "old", StringComparison.Ordinal),
            "",
            new ConnectionOptions()
        );
        var ended = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            wrong.ThumbnailAsync("a.jpg", 256, Token)
        );

        Assert.IsNull(refused);
        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, ended.Kind);
    }

    [TestMethod]
    public async Task DeletesGoToTheTrash()
    {
        _cloud.Folder("Old");
        _cloud.File("Old/a.txt", "x");
        await using var storage = Open();

        await storage.DeleteAsync("Old", Token);

        CollectionAssert.AreEqual(new[] { "Old" }, _cloud.Trashed);
        Assert.IsNull(await storage.GetAsync("Old/a.txt", Token));
    }

    [TestMethod]
    public async Task APlainWebDavConnectionAsksNoneOfNextcloudsProperties()
    {
        _cloud.File("a.jpg", "abc");
        var plain = new WebDavProvider(new OutboundPolicy(() => _cloud), new SpooledUploads(_spools));
        await using var storage = plain.Open(
            FakeWebDav.NextcloudCredentials().Replace(",\"server\":\"https://nas.example/cloud/\"", ""),
            "",
            new ConnectionOptions()
        );

        var item = await storage.GetAsync("a.jpg", Token);

        Assert.IsNull(item!.Id);
        Assert.IsFalse(item.ReadOnly);
        Assert.DoesNotContain("oc:fileid", _cloud.Sent("PROPFIND").Single().Body);
        await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ThumbnailAsync("a.jpg", 64, Token));
    }

    private IRemoteStorage Open(string root = "") =>
        _provider.Open(FakeWebDav.NextcloudCredentials(), root, new ConnectionOptions());

    private static async Task<string> TextAsync(RemoteContent content)
    {
        using var reader = new StreamReader(content.Stream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }
}
