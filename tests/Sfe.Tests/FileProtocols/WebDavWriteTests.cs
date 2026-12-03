using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="WebDavStorage"/>'s changes against <see cref="FakeWebDav"/>: new folders, moves, copies and their name
/// clashes, deletes for good, and uploads kept on the server's disk until sent in one <c>PUT</c>.
/// </summary>
[TestClass]
public sealed class WebDavWriteTests
{
    private readonly FakeWebDav _dav = new();
    private string _spools = null!;
    private WebDavProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new WebDavProvider(new OutboundPolicy(() => _dav), new SpooledUploads(_spools));
        _dav.Folder("Shelf");
        _dav.Folder("Shelf/Trips");
        _dav.File("Shelf/a.mp4", "0123456789");
        _dav.File("Shelf/b.jpg", "bee");
    }

    [TestCleanup]
    public void Cleanup()
    {
        _dav.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task AFolderIsMadeAndANameTakenOrAMissingFolderRefused()
    {
        await using var storage = Open();

        var made = await storage.CreateFolderAsync("Shelf/New", Token);
        var taken = await FailsAsync(() => storage.CreateFolderAsync("Shelf/Trips", Token));
        var missing = await FailsAsync(() => storage.CreateFolderAsync("Nowhere/New", Token));

        Assert.AreEqual(("New", "Shelf/New", true), (made.Name, made.Path, made.IsFolder));
        Assert.IsTrue(_dav.Has("Shelf/New"));
        StringAssert.EndsWith(_dav.Sent("MKCOL").First().Request.RequestUri!.AbsoluteUri, "/Shelf/New/");
        Assert.AreEqual((RemoteErrorKind.Exists, RemoteErrorKind.NotFound), (taken, missing));
    }

    [TestMethod]
    public async Task AFolderAlreadyThereIsTakenWhateverTheServerAnswersToMakingIt()
    {
        _dav.MakesFoldersTwice = true;
        await using var storage = Open();

        var taken = await FailsAsync(() => storage.CreateFolderAsync("Shelf/Trips", Token));

        Assert.AreEqual(RemoteErrorKind.Exists, taken);
        Assert.IsEmpty(_dav.Sent("MKCOL"));
    }

    [TestMethod]
    public async Task AMoveSaysWhereToAndNeverOverwritesUnasked()
    {
        await using var storage = Open();

        var moved = await storage.MoveAsync("Shelf/a.mp4", "Shelf/Trips/a.mp4", RemoteConflict.Fail, Token);
        var renamed = await storage.MoveAsync("Shelf/Trips", "Shelf/Journeys", RemoteConflict.Fail, Token);

        Assert.AreEqual(("Shelf/Trips/a.mp4", (long?)10), (moved.Path, moved.Size));
        Assert.AreEqual(("Shelf/Journeys", true), (renamed.Path, renamed.IsFolder));
        Assert.AreEqual("0123456789", _dav.Text("Shelf/Journeys/a.mp4"));
        Assert.IsFalse(_dav.Has("Shelf/a.mp4"));
        var (request, _) = _dav.Sent("MOVE").Last();
        Assert.AreEqual(FakeWebDav.Address + "Shelf/Journeys/", request.Headers.GetValues("Destination").Single());
        Assert.AreEqual("F", request.Headers.GetValues("Overwrite").Single());
    }

    [TestMethod]
    public async Task AClashFailsKeepsBothOrReplacesAFile()
    {
        await using var storage = Open();

        var failed = await FailsAsync(() =>
            storage.CopyAsync("Shelf/b.jpg", "Shelf/a.mp4", RemoteConflict.Fail, Token)
        );
        var both = await storage.CopyAsync("Shelf/b.jpg", "Shelf/b.jpg", RemoteConflict.KeepBoth, Token);
        var replaced = await storage.CopyAsync("Shelf/b.jpg", "Shelf/a.mp4", RemoteConflict.Replace, Token);
        var folder = await FailsAsync(() =>
            storage.CopyAsync("Shelf/b.jpg", "Shelf/Trips", RemoteConflict.Replace, Token)
        );

        Assert.AreEqual(RemoteErrorKind.Exists, failed);
        Assert.AreEqual("Shelf/b (2).jpg", both.Path);
        Assert.AreEqual("bee", _dav.Text("Shelf/b (2).jpg"));
        Assert.AreEqual(("Shelf/a.mp4", "bee"), (replaced.Path, _dav.Text("Shelf/a.mp4")));
        Assert.AreEqual("T", _dav.Sent("COPY").Last().Request.Headers.GetValues("Overwrite").Single());
        Assert.AreEqual("infinity", _dav.Sent("COPY").Last().Request.Headers.GetValues("Depth").Single());
        Assert.AreEqual(RemoteErrorKind.Exists, folder);
    }

    [TestMethod]
    public async Task AFolderIsCopiedWholeAndNeverIntoItself()
    {
        _dav.File("Shelf/Trips/c.txt", "sea");
        await using var storage = Open();

        var copy = await storage.CopyAsync("Shelf/Trips", "Shelf/Trips copy", RemoteConflict.Fail, Token);
        var into = await FailsAsync(() => storage.MoveAsync("Shelf", "Shelf/Trips/Shelf", RemoteConflict.Fail, Token));
        var top = await FailsAsync(() => storage.MoveAsync("", "Elsewhere", RemoteConflict.Fail, Token));

        Assert.AreEqual(("Shelf/Trips copy", true), (copy.Path, copy.IsFolder));
        Assert.AreEqual("sea", _dav.Text("Shelf/Trips copy/c.txt"));
        Assert.AreEqual("sea", _dav.Text("Shelf/Trips/c.txt"));
        Assert.AreEqual((RemoteErrorKind.Refused, RemoteErrorKind.NotFound), (into, top));
    }

    [TestMethod]
    public async Task ADeleteIsForGood()
    {
        _dav.File("Shelf/Trips/c.txt", "sea");
        await using var storage = Open();

        await storage.DeleteAsync("Shelf/Trips", Token);
        await storage.DeleteAsync("Shelf/b.jpg", Token);
        var missing = await FailsAsync(() => storage.DeleteAsync("Shelf/none", Token));
        var top = await FailsAsync(() => storage.DeleteAsync("", Token));

        Assert.IsFalse(_dav.Has("Shelf/Trips") || _dav.Has("Shelf/Trips/c.txt") || _dav.Has("Shelf/b.jpg"));
        StringAssert.EndsWith(_dav.Sent("DELETE").First().Request.RequestUri!.AbsoluteUri, "/Shelf/Trips/");
        Assert.AreEqual((RemoteErrorKind.NotFound, RemoteErrorKind.Refused), (missing, top));
    }

    [TestMethod]
    public async Task AnUploadIsKeptOnTheServerThenSentInOnePutWithItsFolders()
    {
        var modified = new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero);
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("Shelf/New/Deep/c.txt", 6, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("abc"), Token);
        var wrong = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.AppendUploadAsync(upload, 1, Bytes("x"), Token)
        );
        await storage.AppendUploadAsync(upload, 3, Bytes("def"), Token);
        Assert.IsEmpty(_dav.Sent("PUT"));
        var target = new RemoteUploadTarget("Shelf/New/Deep/c.txt", 6, RemoteConflict.Fail, modified);
        var item = await storage.FinishUploadAsync(upload, target, Token);

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)3), (wrong.Kind, wrong.Offset));
        Assert.AreEqual(("Shelf/New/Deep/c.txt", (long?)6), (item.Path, item.Size));
        Assert.AreEqual("abcdef", _dav.Text("Shelf/New/Deep/c.txt"));
        Assert.AreEqual(modified.UtcDateTime, _dav.ModifiedOf("Shelf/New/Deep/c.txt"));
        var (put, _) = _dav.Sent("PUT").Single();
        Assert.AreEqual("*", put.Headers.IfNoneMatch.Single().Tag);
        Assert.IsEmpty(Directory.GetFiles(_spools));
    }

    [TestMethod]
    public async Task AnUploadOverATakenNameFailsKeepsBothOrReplaces()
    {
        await using var storage = Open();

        var failed = await FailsAsync(() => UploadAsync(storage, "Shelf/b.jpg", "new", RemoteConflict.Fail));
        var both = await UploadAsync(storage, "Shelf/b.jpg", "two", RemoteConflict.KeepBoth);
        var replaced = await UploadAsync(storage, "Shelf/b.jpg", "new", RemoteConflict.Replace);

        Assert.AreEqual(RemoteErrorKind.Exists, failed);
        Assert.AreEqual(("Shelf/b (2).jpg", "two"), (both.Path, _dav.Text("Shelf/b (2).jpg")));
        Assert.AreEqual(("Shelf/b.jpg", "new"), (replaced.Path, _dav.Text("Shelf/b.jpg")));
        Assert.IsEmpty(_dav.Sent("PUT").Last().Request.Headers.IfNoneMatch);
    }

    [TestMethod]
    public async Task AnUploadGoesOnWithAnotherStorageAndIsHeldUntilAllIsSent()
    {
        string upload;
        await using (var first = Open())
        {
            upload = await first.BeginUploadAsync("Shelf/c.txt", 4, Token);
            await first.AppendUploadAsync(upload, 0, Bytes("ab"), Token);
        }
        await using var storage = Open();
        var target = new RemoteUploadTarget("Shelf/c.txt", 4, RemoteConflict.Fail);

        var early = await FailsAsync(() => storage.FinishUploadAsync(upload, target, Token));
        await storage.AppendUploadAsync(upload, 2, Bytes("cd"), Token);
        await storage.FinishUploadAsync(upload, target, Token);

        Assert.AreEqual(RemoteErrorKind.Refused, early);
        Assert.AreEqual("abcd", _dav.Text("Shelf/c.txt"));
        Assert.AreEqual(
            RemoteErrorKind.NotFound,
            await FailsAsync(() => storage.FinishUploadAsync(upload, target, Token))
        );
    }

    [TestMethod]
    public async Task APutRefusedKeepsTheParts()
    {
        _dav.Failures["Shelf/c.txt"] = () => new HttpResponseMessage(System.Net.HttpStatusCode.InsufficientStorage);
        await using var storage = Open();
        var upload = await storage.BeginUploadAsync("Shelf/c.txt", 2, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("ab"), Token);
        var target = new RemoteUploadTarget("Shelf/c.txt", 2, RemoteConflict.Fail);

        var full = await FailsAsync(() => storage.FinishUploadAsync(upload, target, Token));
        _dav.Failures.Clear();
        await storage.FinishUploadAsync(upload, target, Token);

        Assert.AreEqual(RemoteErrorKind.TooLarge, full);
        Assert.AreEqual("ab", _dav.Text("Shelf/c.txt"));
    }

    private async Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        string text,
        RemoteConflict conflict
    )
    {
        var upload = await storage.BeginUploadAsync(path, text.Length, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes(text), Token);
        return await storage.FinishUploadAsync(upload, new RemoteUploadTarget(path, text.Length, conflict), Token);
    }

    private static async Task<RemoteErrorKind> FailsAsync(Func<Task> action) =>
        (await Assert.ThrowsExactlyAsync<RemoteStorageException>(action)).Kind;

    private IRemoteStorage Open() => _provider.Open(FakeWebDav.Credentials(), "", new ConnectionOptions());

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));
}
