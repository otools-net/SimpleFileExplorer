using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="S3Storage"/> against <see cref="FakeS3"/>: what <c>FakeStorageTests</c> asserts of every storage
/// (pages, missing items, the root folder, ranges, uploads, conflicts, moves and copies, deletes, failures), where S3
/// differs said so (names by case, no trash, no change cursor), and how folders live as prefixes.
/// </summary>
[TestClass]
public sealed class S3StorageTests
{
    private readonly FakeS3 _s3 = new();
    private string _spools = null!;
    private S3Provider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new S3Provider(new OutboundPolicy(() => _s3), new SpooledUploads(_spools), TimeProvider.System);
        _s3.File("Photos/a.jpg", "aaa")
            .File("Photos/b.jpg", "bbbb")
            .File("Photos/2024/c.jpg", "c")
            .File("notes.txt", "0123456789")
            .Folder("Empty");
    }

    [TestCleanup]
    public void Cleanup()
    {
        _s3.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    private IRemoteStorage Open(string root = "", S3Limits? limits = null) =>
        _provider.Open(FakeS3.Credentials(), root, new ConnectionOptions(), limits ?? S3Limits.Default);

    [TestMethod]
    public async Task ListsAFolderPageByPage()
    {
        _s3.PageSize = 2;
        await using var storage = Open();

        var first = await storage.ListAsync("Photos", null, Token);
        var all = await ListAllAsync(storage, "Photos");

        Assert.HasCount(2, first.Items);
        Assert.IsNotNull(first.Cursor);
        CollectionAssert.AreEquivalent(
            new[] { "Photos/a.jpg", "Photos/b.jpg", "Photos/2024" },
            all.Select(i => i.Path).ToArray()
        );
        var folder = all.Single(i => i.IsFolder);
        Assert.IsNull(folder.Size);
        Assert.IsNull(folder.Modified);
        var b = all.Single(i => i.Name == "b.jpg");
        Assert.AreEqual((4L, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)), (b.Size!.Value, b.Modified!.Value));
        StringAssert.Contains(_s3.Requests[0].RequestUri!.Query, "max-keys=1000");
    }

    [TestMethod]
    public async Task APageCursorKeepsItsPlaceWhenItemsBeforeItAreDeleted()
    {
        _s3.PageSize = 2;
        await using var storage = Open();
        var first = await storage.ListAsync("Photos", null, Token);

        foreach (var item in first.Items)
            await storage.DeleteAsync(item.Path, Token);
        var next = await storage.ListAsync("Photos", first.Cursor, Token);

        Assert.HasCount(1, next.Items);
        Assert.IsNull(next.Cursor);
        CollectionAssert.DoesNotContain(first.Items.Select(i => i.Path).ToList(), next.Items[0].Path);
    }

    [TestMethod]
    public async Task AMissingFolderIsNotFoundAndAMissingItemIsNull()
    {
        await using var storage = Open();

        var failure = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("Nowhere", null, Token)
        );
        var aFile = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("notes.txt", null, Token)
        );

        Assert.AreEqual((RemoteErrorKind.NotFound, RemoteErrorKind.NotFound), (failure.Kind, aFile.Kind));
        Assert.IsNull(await storage.GetAsync("Nowhere/x", Token));
        Assert.IsTrue((await storage.GetAsync("", Token))!.IsFolder);
        Assert.IsTrue((await storage.GetAsync("Photos", Token))!.IsFolder, "a folder of keys, without a marker");
        Assert.IsEmpty((await storage.ListAsync("Empty", null, Token)).Items, "a marker is not an item");
    }

    [TestMethod]
    public async Task ARootedStorageSeesOnlyItsFolder()
    {
        await using var storage = Open("Photos");

        var all = await ListAllAsync(storage, "");

        CollectionAssert.AreEquivalent(new[] { "a.jpg", "b.jpg", "2024" }, all.Select(i => i.Path).ToArray());
        Assert.IsNull(await storage.GetAsync("notes.txt", Token));
        Assert.AreEqual("2024/c.jpg", (await storage.GetAsync("2024/c.jpg", Token))!.Path);
    }

    [TestMethod]
    public async Task NamesDifferingByCaseAreOtherItems()
    {
        await using var storage = Open();

        // S3 keys compare by their bytes: the capability says so (CaseInsensitiveNames false).
        Assert.IsNull(await storage.GetAsync("photos/A.JPG", Token));
        var made = await storage.CreateFolderAsync("PHOTOS", Token);

        Assert.AreEqual("PHOTOS", made.Path);
        Assert.IsFalse(_provider.Capabilities.CaseInsensitiveNames);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreEscapedOnceAndReadBack()
    {
        await using var storage = Open();
        string[] names = ["A b#c", "50% été?", "emoji 🎞", "x+y=z&w"];

        foreach (var name in names)
            await storage.CreateFolderAsync(name, Token);
        await UploadAsync(storage, "A b#c/50% file+.txt", "hello");
        var listed = (await ListAllAsync(storage, "")).Where(i => i.IsFolder).Select(i => i.Name).ToHashSet();
        var inside = (await storage.ListAsync("A b#c", null, Token)).Items.Single();

        Assert.IsTrue(names.All(listed.Contains));
        Assert.AreEqual(("A b#c/50% file+.txt", 5L), (inside.Path, inside.Size!.Value));
        Assert.IsTrue(_s3.Has("A b#c/50% file+.txt"));
        Assert.AreEqual("hello", await TextAsync(storage, "A b#c/50% file+.txt"));
    }

    [TestMethod]
    public async Task KeysSfeCantNameAreLeftOut()
    {
        _s3.File("odd//double.txt").File("odd/./dot.txt").File("odd/fine.txt");
        await using var storage = Open();

        var items = await ListAllAsync(storage, "odd");

        CollectionAssert.AreEqual(new[] { "odd/fine.txt" }, items.Select(i => i.Path).ToArray());
    }

    [TestMethod]
    public async Task ReadsAFileWholeOrInPart()
    {
        await using var storage = Open();

        await using var whole = await storage.OpenReadAsync("notes.txt", null, Token);
        await using var part = await storage.OpenReadAsync("notes.txt", new RemoteRange(2, 5), Token);
        await using var tail = await storage.OpenReadAsync("notes.txt", new RemoteRange(7), Token);

        Assert.AreEqual("0123456789", await ReadAsync(whole));
        Assert.IsNull(whole.Range);
        Assert.AreEqual("2345", await ReadAsync(part));
        Assert.AreEqual(new RemoteRange(2, 5), part.Range);
        Assert.AreEqual(10, part.TotalLength);
        Assert.AreEqual("789", await ReadAsync(tail));
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("none.txt", null, Token)
        );
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
    }

    [TestMethod]
    public async Task UploadsInPartsAndRefusesAPartOutOfPlace()
    {
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("Photos/hello.txt", 11, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("hello "), Token);
        var misplaced = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.AppendUploadAsync(upload, 3, Bytes("xxx"), Token)
        );
        Assert.IsEmpty(_s3.Sent(HttpMethod.Put), "nothing is sent before the finish");
        await storage.AppendUploadAsync(upload, 6, Bytes("world"), Token);
        var item = await storage.FinishUploadAsync(
            upload,
            new RemoteUploadTarget("Photos/hello.txt", 11, RemoteConflict.Fail),
            Token
        );

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)6), (misplaced.Kind, misplaced.Offset));
        Assert.AreEqual(("Photos/hello.txt", 11L), (item.Path, item.Size!.Value));
        Assert.AreEqual("hello world", _s3.Text("Photos/hello.txt"));
        Assert.IsEmpty(Directory.GetFiles(_spools), "the spool file goes once sent");
    }

    [TestMethod]
    public async Task AnUploadIntoAMissingFolderIsNotFound()
    {
        await using var storage = Open();

        var failure = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            UploadAsync(storage, "Nowhere/a.txt", "x")
        );

        Assert.AreEqual(RemoteErrorKind.NotFound, failure.Kind);
        Assert.IsFalse(_s3.Has("Nowhere/a.txt"));
    }

    [TestMethod]
    public async Task AnUploadMeetingAFileFollowsTheConflictChoice()
    {
        await using var storage = Open();

        var failure = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            UploadAsync(storage, "notes.txt", "x")
        );
        var kept = await UploadAsync(storage, "notes.txt", "second", RemoteConflict.KeepBoth);
        var again = await UploadAsync(storage, "notes.txt", "fourth", RemoteConflict.KeepBoth);
        var replaced = await UploadAsync(storage, "notes.txt", "third", RemoteConflict.Replace);

        Assert.AreEqual(RemoteErrorKind.Exists, failure.Kind);
        Assert.AreEqual(("notes (2).txt", "notes (3).txt"), (kept.Path, again.Path));
        Assert.AreEqual("notes.txt", replaced.Path);
        Assert.AreEqual(("third", "second"), (_s3.Text("notes.txt"), _s3.Text("notes (2).txt")));
        var named = _s3.Sent(HttpMethod.Get).Select(r => r.RequestUri!.Query).Where(q => q.Contains("notes"));
        Assert.IsTrue(named.All(q => q.Contains("prefix=notes%20%28")), "free names are looked for by their start");
    }

    [TestMethod]
    public async Task MovesAndCopiesAFolderWithEverythingInIt()
    {
        await using var storage = Open();

        var copy = await storage.CopyAsync("Photos", "Backup", RemoteConflict.Fail, Token);
        var moved = await storage.MoveAsync("Photos", "Empty/Pictures", RemoteConflict.Fail, Token);

        Assert.IsTrue(copy.IsFolder);
        Assert.AreEqual(("Empty/Pictures", true), (moved.Path, moved.IsFolder));
        Assert.AreEqual("c", _s3.Text("Backup/2024/c.jpg"));
        Assert.AreEqual("c", _s3.Text("Empty/Pictures/2024/c.jpg"));
        Assert.IsFalse(_s3.Keys.Any(k => k.StartsWith("Photos/", StringComparison.Ordinal)));
        Assert.IsNull(await storage.GetAsync("Photos", Token));
    }

    [TestMethod]
    public async Task AMoveMeetingSomethingFailsAndAFolderNeverGoesIntoItself()
    {
        await using var storage = Open();

        var exists = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("Photos/a.jpg", "Photos/b.jpg", RemoteConflict.Fail, Token)
        );
        var inside = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("Photos", "Photos/2024/Photos", RemoteConflict.Fail, Token)
        );
        var overFolder = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("notes.txt", "Empty", RemoteConflict.Replace, Token)
        );
        var noFolder = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("notes.txt", "Nowhere/notes.txt", RemoteConflict.Fail, Token)
        );
        var renamed = await storage.MoveAsync("Photos/a.jpg", "Photos/A.JPG", RemoteConflict.Fail, Token);

        Assert.AreEqual(RemoteErrorKind.Exists, exists.Kind);
        Assert.AreEqual(RemoteErrorKind.Refused, inside.Kind);
        Assert.AreEqual(RemoteErrorKind.Exists, overFolder.Kind);
        Assert.AreEqual(RemoteErrorKind.NotFound, noFolder.Kind);
        Assert.AreEqual("Photos/A.JPG", renamed.Path);
        Assert.AreEqual(("aaa", "bbbb"), (_s3.Text("Photos/A.JPG"), _s3.Text("Photos/b.jpg")));
        Assert.IsFalse(_s3.Has("Photos/a.jpg"));
    }

    [TestMethod]
    public async Task DeletesForGoodAndNeverTheRoot()
    {
        await using var storage = Open();

        await storage.DeleteAsync("Photos", Token);
        var root = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("", Token));
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.DeleteAsync("Photos", Token)
        );

        Assert.IsFalse(_s3.Keys.Any(k => k.StartsWith("Photos", StringComparison.Ordinal)));
        Assert.AreEqual((RemoteErrorKind.NotFound, RemoteErrorKind.NotFound), (root.Kind, missing.Kind));
        Assert.IsTrue(_s3.Has("notes.txt"));
        Assert.IsFalse(_provider.Capabilities.OwnTrash);
    }

    [TestMethod]
    public async Task AFolderStaysWhenItsLastItemGoes()
    {
        await using var storage = Open();

        await storage.DeleteAsync("Photos/2024/c.jpg", Token);
        await storage.MoveAsync("Photos/a.jpg", "a.jpg", RemoteConflict.Fail, Token);

        Assert.IsTrue((await storage.GetAsync("Photos/2024", Token))!.IsFolder);
        Assert.IsTrue(_s3.Has("Photos/2024/"), "its marker");
        Assert.IsFalse(_s3.Has("Photos/"), "Photos still holds b.jpg: no marker needed");
    }

    [TestMethod]
    public async Task TellsNoChangesThumbnailsNorSpace()
    {
        await using var storage = Open();

        var changes = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ChangesAsync(null, Token));
        var thumbnail = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ThumbnailAsync("Photos/a.jpg", 128, Token)
        );

        Assert.AreEqual((RemoteErrorKind.NotSupported, RemoteErrorKind.NotSupported), (changes.Kind, thumbnail.Kind));
        Assert.IsNull(await storage.SpaceAsync(Token));
    }

    private async Task<List<RemoteItem>> ListAllAsync(IRemoteStorage storage, string path)
    {
        var items = new List<RemoteItem>();
        string? cursor = null;
        do
        {
            var page = await storage.ListAsync(path, cursor, Token);
            items.AddRange(page.Items);
            cursor = page.Cursor;
        } while (cursor is not null);
        return items;
    }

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
        return await ReadAsync(content);
    }

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static async Task<string> ReadAsync(RemoteContent content) =>
        await new StreamReader(content.Stream).ReadToEndAsync();
}
