using System.Text;
using System.Web;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// The writes of <see cref="GoogleDriveStorage"/> against <see cref="FakeGoogleDrive"/>: new folders, moves and
/// renames by parents, copies (folders item by item), deletes into Drive's trash, name clashes checked by SFE (Drive
/// allows duplicates), the tops never changed, and uploads in resumable sessions. No test calls Google.
/// </summary>
[TestClass]
public sealed class GoogleDriveWriteTests
{
    private const int Part = 256 * 1024;

    private readonly FakeGoogleDrive _google = new();
    private string _secretsFolder = null!;
    private GoogleDriveProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _secretsFolder = Path.Combine(Path.GetTempPath(), $"sfe-secrets-{Guid.NewGuid():N}");
        var secrets = new ProviderSecrets(_secretsFolder);
        secrets.Set(GoogleDriveProvider.GoogleDriveKind, FakeGoogleDrive.ClientSecret);
        _provider = new GoogleDriveProvider(new OutboundPolicy(() => _google), secrets);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _google.Dispose();
        if (Directory.Exists(_secretsFolder))
            Directory.Delete(_secretsFolder, true);
    }

    [TestMethod]
    public async Task AFolderIsMadeThenRenamedAndMovedByItsParents()
    {
        var photos = _google.Folder("root", "Photos");
        await using var storage = Open();

        var made = await storage.CreateFolderAsync("My Drive/New", Token);
        var taken = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CreateFolderAsync("My Drive/New", Token)
        );
        var moved = await storage.MoveAsync("My Drive/New", "My Drive/Photos/Renamed", RemoteConflict.Fail, Token);

        Assert.AreEqual(("My Drive/New", true), (made.Path, made.IsFolder));
        Assert.AreEqual(RemoteErrorKind.Exists, taken.Kind);
        Assert.AreEqual(("My Drive/Photos/Renamed", made.Id), (moved.Path, moved.Id));
        var change = HttpUtility.ParseQueryString(_google.Last($"/drive/v3/files/{made.Id}").Request.RequestUri!.Query);
        Assert.AreEqual((photos, FakeGoogleDrive.RootId), (change["addParents"], change["removeParents"]));
        Assert.AreEqual("Renamed", Assert.ContainsSingle(_google.ChildrenOf(photos)).Name);
        Assert.IsNull(await storage.GetAsync("My Drive/New", Token));
        Assert.IsNotNull(await storage.GetAsync("My Drive/Photos/Renamed", Token));
    }

    [TestMethod]
    public async Task ARenameInPlaceKeepsTheParents()
    {
        var file = _google.File("root", "a.txt", "a");
        await using var storage = Open();

        var renamed = await storage.MoveAsync("My Drive/a.txt", "My Drive/b.txt", RemoteConflict.Fail, Token);

        Assert.AreEqual(("My Drive/b.txt", file), (renamed.Path, renamed.Id));
        var change = _google.Last($"/drive/v3/files/{file}");
        Assert.IsNull(HttpUtility.ParseQueryString(change.Request.RequestUri!.Query)["addParents"]);
        StringAssert.Contains(change.Body, "\"name\":\"b.txt\"");
    }

    [TestMethod]
    public async Task TheTopsAndAFolderGoingIntoItselfAreRefused()
    {
        var folder = _google.Folder("root", "A");
        _google.Folder(folder, "B");
        _google.SharedDrive("Team", "0ATeamDrive");
        await using var storage = Open();
        await using var rooted = Open("My Drive/A");

        var intoItself = await FailureAsync(() =>
            storage.MoveAsync("My Drive/A", "My Drive/A/B/A", RemoteConflict.Fail, Token)
        );
        var myDrive = await FailureAsync(() => storage.DeleteAsync("My Drive", Token));
        var drive = await FailureAsync(() =>
            storage.MoveAsync("Shared drives/Team", "My Drive/Team", RemoteConflict.Fail, Token)
        );
        var newDrive = await FailureAsync(() => storage.CreateFolderAsync("Shared drives/New", Token));
        var top = await FailureAsync(() => storage.CreateFolderAsync("New", Token));
        var connectionTop = await FailureAsync(() => rooted.DeleteAsync("", Token));

        Assert.AreEqual(RemoteErrorKind.Refused, intoItself.Kind);
        CollectionAssert.AreEqual(
            new[]
            {
                RemoteErrorKind.Refused,
                RemoteErrorKind.Refused,
                RemoteErrorKind.Refused,
                RemoteErrorKind.Refused,
            },
            new[] { myDrive.Kind, drive.Kind, newDrive.Kind, top.Kind }
        );
        Assert.AreEqual(RemoteErrorKind.NotFound, connectionTop.Kind);
        Assert.IsFalse(_google.IsTrashed(folder));
        Assert.IsFalse(
            _google.Requests.Any(r =>
                r.Request.RequestUri!.Host == "www.googleapis.com" && r.Request.Method != HttpMethod.Get
            )
        );
    }

    [TestMethod]
    public async Task AFileIsCopiedAndAFolderItemByItem()
    {
        var album = _google.Folder("root", "Album");
        _google.File(album, "one.jpg", "1");
        var inner = _google.Folder(album, "Inner");
        _google.File(inner, "two.jpg", "2");
        await using var storage = Open();

        var file = await storage.CopyAsync("My Drive/Album/one.jpg", "My Drive/one.jpg", RemoteConflict.Fail, Token);
        var folder = await storage.CopyAsync("My Drive/Album", "My Drive/Copy", RemoteConflict.Fail, Token);

        Assert.AreEqual(("My Drive/one.jpg", "1"), (file.Path, _google.TextOf(file.Id!)));
        Assert.AreEqual(("My Drive/Copy", true), (folder.Path, folder.IsFolder));
        Assert.AreEqual("Inner|one.jpg", string.Join("|", _google.ChildrenOf(folder.Id!).Select(c => c.Name)));
        var innerCopy = _google.IdOf(folder.Id!, "Inner");
        Assert.AreNotEqual(inner, innerCopy);
        Assert.AreEqual("2", _google.TextOf(_google.IdOf(innerCopy, "two.jpg")));
        Assert.HasCount(2, _google.ChildrenOf(album));
    }

    [TestMethod]
    public async Task ADeleteGoesToDrivesTrash()
    {
        var folder = _google.Folder("root", "Old");
        var file = _google.File(folder, "a.txt", "a");
        await using var storage = Open();
        Assert.IsNotNull(await storage.GetAsync("My Drive/Old/a.txt", Token));

        await storage.DeleteAsync("My Drive/Old", Token);

        Assert.IsTrue(_google.IsTrashed(folder));
        Assert.IsTrue(_google.IsTrashed(file));
        StringAssert.Contains(_google.Last($"/drive/v3/files/{folder}").Body, "\"trashed\":true");
        Assert.IsNull(await storage.GetAsync("My Drive/Old", Token));
        Assert.IsNull(await storage.GetAsync("My Drive/Old/a.txt", Token));
    }

    [TestMethod]
    public async Task ANameTakenIsRefusedNumberedOrReplacedByTheChoice()
    {
        var first = _google.File("root", "a.txt", "old");
        _google.File("root", "b.txt", "new");
        _google.Folder("root", "Folder");
        await using var storage = Open();

        var refused = await FailureAsync(() =>
            storage.CopyAsync("My Drive/b.txt", "My Drive/a.txt", RemoteConflict.Fail, Token)
        );
        var both = await storage.CopyAsync("My Drive/b.txt", "My Drive/a.txt", RemoteConflict.KeepBoth, Token);
        var replaced = await storage.CopyAsync("My Drive/b.txt", "My Drive/a.txt", RemoteConflict.Replace, Token);
        var overFolder = await FailureAsync(() =>
            storage.CopyAsync("My Drive/b.txt", "My Drive/Folder", RemoteConflict.Replace, Token)
        );

        Assert.AreEqual(RemoteErrorKind.Exists, refused.Kind);
        Assert.AreEqual("My Drive/a (2).txt", both.Path);
        Assert.AreEqual("My Drive/a.txt", replaced.Path);
        Assert.IsTrue(_google.IsTrashed(first));
        Assert.AreEqual("new", _google.TextOf(_google.IdOf("root", "a.txt")));
        Assert.AreEqual(RemoteErrorKind.Exists, overFolder.Kind);
    }

    [TestMethod]
    public async Task ADuplicateMovedKeepsItsRealName()
    {
        var a = _google.Folder("root", "A");
        _google.Folder("root", "B");
        _google.File(a, "Report.pdf", "1", id: "1aaaaaaaFirst");
        _google.File(a, "Report.pdf", "2", id: "1bbbbbbbSecond");
        await using var storage = Open();

        var moved = await storage.MoveAsync(
            "My Drive/A/Report [~1aaaaa].pdf",
            "My Drive/B/Report [~1aaaaa].pdf",
            RemoteConflict.Fail,
            Token
        );
        var inPlace = await storage.MoveAsync(
            "My Drive/A/Report.pdf",
            "My Drive/A/Report.pdf",
            RemoteConflict.Fail,
            Token
        );

        Assert.AreEqual(("My Drive/B/Report.pdf", "1aaaaaaaFirst"), (moved.Path, moved.Id));
        Assert.AreEqual(("My Drive/A/Report.pdf", "1bbbbbbbSecond"), (inPlace.Path, inPlace.Id));
    }

    [TestMethod]
    public async Task AnUploadIsAResumableSessionInPartsOfMultiplesOf256KiB()
    {
        var text = new string('a', Part) + "tail";
        var modified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("My Drive/New/Sub/file.txt", text.Length, Token);
        var misplaced = await FailureAsync(() => storage.AppendUploadAsync(upload, Part, Bytes("tail"), Token));
        await storage.AppendUploadAsync(upload, 0, Bytes(text[..Part]), Token);
        await storage.AppendUploadAsync(upload, Part, Bytes("tail"), Token);
        var target = new RemoteUploadTarget("My Drive/New/Sub/file.txt", text.Length, RemoteConflict.Fail, modified);
        var item = await storage.FinishUploadAsync(upload, target, Token);

        StringAssert.StartsWith(upload, $"{text.Length} https://www.googleapis.com/upload/drive/v3/files?");
        var start = _google.Requests.First(r => r.Request.Method == HttpMethod.Post && IsUpload(r.Request));
        Assert.AreEqual($"{text.Length}", start.Request.Headers.GetValues("X-Upload-Content-Length").Single());
        StringAssert.EndsWith(Name(start.Body), ".sfe-partial");
        Assert.AreEqual(RemoteErrorKind.WrongOffset, misplaced.Kind);
        Assert.AreEqual((long?)0, misplaced.Offset);
        Assert.AreEqual(("My Drive/New/Sub/file.txt", (long?)text.Length), (item.Path, item.Size));
        var sub = _google.IdOf(_google.IdOf("root", "New"), "Sub");
        Assert.AreEqual(item.Id, _google.IdOf(sub, "file.txt"));
        Assert.AreEqual(text, _google.TextOf(item.Id!));
        Assert.AreEqual(modified.UtcDateTime, item.Modified);
        var tail = $"bytes {Part}-{text.Length - 1}/{text.Length}";
        CollectionAssert.AreEqual(
            new[] { tail, $"bytes 0-{Part - 1}/{text.Length}", tail, $"bytes */{text.Length}" },
            Ranges().ToArray()
        );
    }

    [TestMethod]
    public async Task APartNotAMultipleOf256KiBOrPastTheEndIsRefusedBeforeItIsSent()
    {
        await using var storage = Open();
        var upload = await storage.BeginUploadAsync("My Drive/file.txt", Part + 10, Token);

        var unaligned = await FailureAsync(() => storage.AppendUploadAsync(upload, 0, Bytes("short"), Token));
        var pastTheEnd = await FailureAsync(() =>
            storage.AppendUploadAsync(upload, 0, Bytes(new string('a', Part + 11)), Token)
        );
        var elsewhere = await FailureAsync(() =>
            storage.AppendUploadAsync("10 https://example.org/upload/drive/v3/files?upload_id=1", 0, Bytes("x"), Token)
        );

        Assert.AreEqual((RemoteErrorKind.Refused, RemoteErrorKind.Refused), (unaligned.Kind, pastTheEnd.Kind));
        Assert.AreEqual(RemoteErrorKind.NotFound, elsewhere.Kind);
        Assert.AreEqual(0, Ranges().Count());
    }

    [TestMethod]
    public async Task AnEmptyFileIsMadeAtTheFinish()
    {
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("My Drive/empty.txt", 0, Token);
        var item = await storage.FinishUploadAsync(upload, new("My Drive/empty.txt", 0, RemoteConflict.Fail), Token);

        Assert.AreEqual(("My Drive/empty.txt", (long?)0), (item.Path, item.Size));
        Assert.AreEqual("bytes */0", Ranges().Single());
    }

    [TestMethod]
    public async Task AnUploadMeetingAFileFollowsTheChoiceAndAnUnfinishedOneIsRefused()
    {
        _google.File("root", "notes.txt", "old");
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("My Drive/notes.txt", 3, Token);
        var unfinished = await FailureAsync(() =>
            storage.FinishUploadAsync(upload, new("My Drive/notes.txt", 3, RemoteConflict.KeepBoth), Token)
        );
        await storage.AppendUploadAsync(upload, 0, Bytes("new"), Token);
        var refused = await FailureAsync(() =>
            storage.FinishUploadAsync(upload, new("My Drive/notes.txt", 3, RemoteConflict.Fail), Token)
        );
        var kept = await storage.FinishUploadAsync(
            upload,
            new("My Drive/notes.txt", 3, RemoteConflict.KeepBoth),
            Token
        );

        Assert.AreEqual(RemoteErrorKind.Refused, unfinished.Kind);
        Assert.AreEqual(RemoteErrorKind.Exists, refused.Kind);
        Assert.AreEqual("My Drive/notes (2).txt", kept.Path);
        Assert.AreEqual("new", _google.TextOf(kept.Id!));
        Assert.AreEqual("old", _google.TextOf(_google.IdOf("root", "notes.txt")));
    }

    [TestMethod]
    public async Task ARootedConnectionWritesInsideItsFolder()
    {
        var photos = _google.Folder("root", "Photos");
        await using var storage = Open("My Drive/Photos");

        var made = await storage.CreateFolderAsync("New", Token);
        var upload = await storage.BeginUploadAsync("New/a.txt", 1, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("a"), Token);
        var file = await storage.FinishUploadAsync(upload, new("New/a.txt", 1, RemoteConflict.Fail), Token);

        Assert.AreEqual(("New", "New/a.txt"), (made.Path, file.Path));
        Assert.AreEqual(made.Id, _google.IdOf(photos, "New"));
        Assert.AreEqual(file.Id, _google.IdOf(made.Id!, "a.txt"));
    }

    private IRemoteStorage Open(string root = "")
    {
        var options = new ConnectionOptions();
        options.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientId", FakeGoogleDrive.ClientId);
        return _provider.Open(FakeGoogleDrive.RefreshToken, root, options);
    }

    private IEnumerable<string> Ranges() =>
        _google
            .Requests.Where(r => r.Request.Method == HttpMethod.Put && IsUpload(r.Request))
            .Select(r => r.Request.Content!.Headers.GetValues("Content-Range").Single());

    private static bool IsUpload(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath == "/upload/drive/v3/files";

    private static string Name(string metadata) =>
        System.Text.Json.Nodes.JsonNode.Parse(metadata)!["name"]!.GetValue<string>();

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static async Task<RemoteStorageException> FailureAsync(Func<Task> call) =>
        await Assert.ThrowsExactlyAsync<RemoteStorageException>(call);
}
