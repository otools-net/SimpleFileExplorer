using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;
using static Otools.Net.Sfe.Tests.Infrastructure.Connections.LiveWebDavServer;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="WebDavProvider"/> (or <c>NextcloudProvider</c>, its WebDAV part) against a real server: inconclusive
/// unless <c>SFE_TEST_WEBDAV_ADDRESS</c> names a folder's address (a Nextcloud's, with <c>SFE_TEST_WEBDAV_KIND</c>
/// <c>nextcloud</c>: <see cref="LiveWebDavServer"/>). <c>agents/tools/webdav-check/run.sh</c> starts two in Docker
/// (Apache mod_dav, rclone) and runs these against each, <c>agents/tools/nextcloud-check/run.sh</c> a Nextcloud.
/// Each test works in a folder of its own, removed after; files of a few kB to 3 MB, no load.
/// </summary>
[TestClass]
[TestCategory("LiveWebDav")]
[DoNotParallelize] // One test at a time: a Nextcloud on SQLite (the check's) answers "database is locked" otherwise.
public sealed class WebDavLiveTests
{
    private string _spools = null!;
    private IConnectionProvider _provider = null!;
    private string _folder = null!;
    private string _credentials = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Address))
            Assert.Inconclusive("Set SFE_TEST_WEBDAV_ADDRESS (agents/tools/webdav-check/run.sh) to run these.");
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = Provider(_spools);
        _credentials = (await _provider.BeginSignInAsync(Start(Password), Token)).Grant!.Credentials;
        _folder = $"sfe-live-{Guid.NewGuid():N}";
        await using var top = _provider.Open(_credentials, "", new ConnectionOptions());
        await top.CreateFolderAsync(_folder, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (string.IsNullOrEmpty(Address))
            return;
        await using (var top = _provider.Open(_credentials, "", new ConnectionOptions()))
            await top.DeleteAsync(_folder, CancellationToken.None);
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task AWrongPasswordIsRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start("wrong"), Token)
        );

        Assert.StartsWith("The server refused the name or password", refused.Message);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreMadeListedAndFound()
    {
        await using var storage = Open();
        string[] names = ["A b#c", "50% été?", "emoji 🎞", "x+y=z&w"];

        foreach (var name in names)
            await storage.CreateFolderAsync(name, Token);
        await UploadAsync(storage, "A b#c/50% file.txt", "hello");
        var listed = (await storage.ListAsync("", null, Token)).Items.Select(i => i.Name).Order().ToArray();
        var inside = (await storage.ListAsync("A b#c", null, Token)).Items.Single();

        CollectionAssert.AreEqual(names.Order().ToArray(), listed);
        Assert.AreEqual(("A b#c/50% file.txt", (long?)5, false), (inside.Path, inside.Size, inside.IsFolder));
        Assert.IsNotNull(inside.Modified);
        Assert.IsTrue((await storage.GetAsync("emoji 🎞", Token))!.IsFolder);
        Assert.IsNull(await storage.GetAsync("none", Token));
        var taken = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CreateFolderAsync("A b#c", Token)
        );
        Assert.AreEqual(RemoteErrorKind.Exists, taken.Kind);
    }

    [TestMethod]
    public async Task AFileUploadedInPartsIsReadWholeAndInPart()
    {
        await using var storage = Open();
        var bytes = new byte[3 * 1024 * 1024];
        new Random(6).NextBytes(bytes);

        var upload = await storage.BeginUploadAsync("Deep/er/big.bin", bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes, 0, 1_000_000), Token);
        await storage.AppendUploadAsync(
            upload,
            1_000_000,
            new MemoryStream(bytes, 1_000_000, bytes.Length - 1_000_000),
            Token
        );
        var item = await storage.FinishUploadAsync(
            upload,
            new RemoteUploadTarget("Deep/er/big.bin", bytes.Length, RemoteConflict.Fail),
            Token
        );
        await using var whole = await storage.OpenReadAsync("Deep/er/big.bin", null, Token);
        await using var part = await storage.OpenReadAsync("Deep/er/big.bin", new RemoteRange(10, 19), Token);

        Assert.AreEqual(bytes.Length, item.Size);
        CollectionAssert.AreEqual(bytes, await BytesAsync(whole));
        var read = await BytesAsync(part);
        CollectionAssert.AreEqual(part.Range is null ? bytes : bytes[10..20], read);
        Assert.AreEqual((long?)bytes.Length, (await storage.GetAsync("Deep/er/big.bin", Token))!.Size);
    }

    [TestMethod]
    public async Task MovesCopiesAndClashesBehaveAsTheContractSays()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Trips", Token);
        await UploadAsync(storage, "Trips/c.txt", "sea");
        await UploadAsync(storage, "a.txt", "aaa");
        await UploadAsync(storage, "b.txt", "bee");

        var moved = await storage.MoveAsync("Trips", "Journeys", RemoteConflict.Fail, Token);
        var copied = await storage.CopyAsync("Journeys", "Journeys copy", RemoteConflict.Fail, Token);
        var failed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CopyAsync("b.txt", "a.txt", RemoteConflict.Fail, Token)
        );
        var both = await storage.CopyAsync("b.txt", "b.txt", RemoteConflict.KeepBoth, Token);
        await storage.MoveAsync("b.txt", "a.txt", RemoteConflict.Replace, Token);
        var into = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("Journeys", "Journeys/In", RemoteConflict.Fail, Token)
        );

        Assert.AreEqual(("Journeys", true), (moved.Path, moved.IsFolder));
        Assert.AreEqual("Journeys copy", copied.Path);
        Assert.AreEqual("sea", await TextAsync(storage, "Journeys copy/c.txt"));
        Assert.AreEqual(RemoteErrorKind.Exists, failed.Kind);
        Assert.AreEqual("b (2).txt", both.Path);
        Assert.AreEqual("bee", await TextAsync(storage, "a.txt"));
        Assert.IsNull(await storage.GetAsync("b.txt", Token));
        Assert.AreEqual(RemoteErrorKind.Refused, into.Kind);
    }

    [TestMethod]
    public async Task AnUploadOntoATakenNameFailsKeepsBothOrReplaces()
    {
        await using var storage = Open();
        await UploadAsync(storage, "n.txt", "one");

        var failed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            UploadAsync(storage, "n.txt", "two")
        );
        var both = await UploadAsync(storage, "n.txt", "two", RemoteConflict.KeepBoth);
        await UploadAsync(storage, "n.txt", "three", RemoteConflict.Replace);

        Assert.AreEqual(RemoteErrorKind.Exists, failed.Kind);
        Assert.AreEqual(("n (2).txt", "two"), (both.Path, await TextAsync(storage, "n (2).txt")));
        Assert.AreEqual("three", await TextAsync(storage, "n.txt"));
    }

    [TestMethod]
    public async Task DeletesAreForGoodAndTheSpaceIsAskedSafely()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Gone", Token);
        await UploadAsync(storage, "Gone/x.txt", "x");

        await storage.DeleteAsync("Gone", Token);
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("Gone", Token));
        var space = await storage.SpaceAsync(Token);

        Assert.IsNull(await storage.GetAsync("Gone", Token));
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
        Assert.IsTrue(space is null || space.Used >= 0);
        TestContext.WriteLine($"Space told: {space}");
    }

    private IRemoteStorage Open() => _provider.Open(_credentials, _folder, new ConnectionOptions());

    private async Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        string text,
        RemoteConflict conflict = RemoteConflict.Fail
    )
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var upload = await storage.BeginUploadAsync(path, bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes), Token);
        return await storage.FinishUploadAsync(upload, new RemoteUploadTarget(path, bytes.Length, conflict), Token);
    }

    private async Task<string> TextAsync(IRemoteStorage storage, string path)
    {
        await using var content = await storage.OpenReadAsync(path, null, Token);
        return Encoding.UTF8.GetString(await BytesAsync(content));
    }

    private async Task<byte[]> BytesAsync(RemoteContent content)
    {
        using var bytes = new MemoryStream();
        await content.Stream.CopyToAsync(bytes, Token);
        return bytes.ToArray();
    }
}
