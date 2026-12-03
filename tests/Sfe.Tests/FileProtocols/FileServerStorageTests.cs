using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="FileServerStorage"/> (SFTP's files) against <see cref="FakeFileServer"/>: paths below the folder signed
/// in to and the root folder, listings with links followed, reads whole and in part, uploads into a partial file,
/// names placed on a clash, moves, deletes of trees (links deleted as links), and what a file server can't do.
/// </summary>
[TestClass]
public sealed class FileServerStorageTests
{
    private const string Home = FakeFileServer.HomeFolder;

    private readonly FakeFileServer _server = new();

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task AFolderIsListedBelowTheRootFolderWithLinksFollowed()
    {
        _server.File($"{Home}/Photos/Sunrise.jpg", "0123456789", new DateTime(2025, 6, 7, 8, 9, 10));
        _server.Folder($"{Home}/Photos/Trips");
        _server.File("/srv/shared/film.mp4", "film");
        _server.Link($"{Home}/Photos/film.mp4", "/srv/shared/film.mp4");
        _server.Link($"{Home}/Photos/Shared", "/srv/shared");
        _server.Link($"{Home}/Photos/broken", "/nowhere");
        await using var storage = Open("Photos");

        var page = await storage.ListAsync("", null, Token);

        var items = page.Items.OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
        Assert.AreEqual("Shared|Sunrise.jpg|Trips|film.mp4", string.Join('|', items.Select(i => i.Name)));
        Assert.AreEqual(("Sunrise.jpg", false, (long?)10), (items[1].Path, items[1].IsFolder, items[1].Size));
        Assert.AreEqual(new DateTime(2025, 6, 7, 8, 9, 10), items[1].Modified);
        Assert.AreEqual((true, false, (long?)4), (items[0].IsFolder, items[3].IsFolder, items[3].Size));
        Assert.IsNull(page.Cursor);
    }

    [TestMethod]
    public async Task ItemsAreFoundAndWhatIsMissingIsNull()
    {
        _server.File($"{Home}/a.txt", "abc");
        await using var storage = Open();

        var top = await storage.GetAsync("", Token);
        var file = await storage.GetAsync("a.txt", Token);

        Assert.AreEqual(("", "", true), (top!.Name, top.Path, top.IsFolder));
        Assert.AreEqual(("a.txt", (long?)3), (file!.Name, file.Size));
        Assert.IsNull(await storage.GetAsync("b.txt", Token));
        var listed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("a.txt", null, Token)
        );
        Assert.AreEqual(RemoteErrorKind.NotFound, listed.Kind);
    }

    [TestMethod]
    public async Task AFileIsReadWholeOrInPart()
    {
        _server.File($"{Home}/a.txt", "0123456789");
        await using var storage = Open();

        await using var whole = await storage.OpenReadAsync("a.txt", null, Token);
        await using var part = await storage.OpenReadAsync("a.txt", new RemoteRange(2, 5), Token);
        await using var tail = await storage.OpenReadAsync("a.txt", new RemoteRange(7), Token);

        Assert.AreEqual(
            ("0123456789", (long?)10, (RemoteRange?)null),
            (await TextAsync(whole), whole.Length, whole.Range)
        );
        Assert.AreEqual(("2345", (long?)4, (long?)10), (await TextAsync(part), part.Length, part.TotalLength));
        Assert.AreEqual(new RemoteRange(2, 5), part.Range);
        Assert.AreEqual(("789", new RemoteRange(7, 9)), (await TextAsync(tail), tail.Range));
        var after = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("a.txt", new RemoteRange(10), Token)
        );
        Assert.AreEqual(RemoteErrorKind.Refused, after.Kind);
    }

    [TestMethod]
    public async Task AnUploadIsWrittenIntoAPartialFileThenNamed()
    {
        await using var storage = Open();

        var upload = await storage.BeginUploadAsync("New/Deeper/a.txt", 6, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("abc"), Token);
        Assert.StartsWith("New/Deeper/a.txt.", upload);
        Assert.AreEqual("abc", _server.Text($"{Home}/{upload}"));
        await storage.AppendUploadAsync(upload, 3, Bytes("def"), Token);
        var modified = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);
        var item = await storage.FinishUploadAsync(
            upload,
            new("New/Deeper/a.txt", 6, RemoteConflict.Fail, modified),
            Token
        );

        Assert.AreEqual(("New/Deeper/a.txt", (long?)6), (item.Path, item.Size));
        Assert.AreEqual("abcdef", _server.Text($"{Home}/New/Deeper/a.txt"));
        Assert.AreEqual(modified.UtcDateTime, _server.ModifiedOf($"{Home}/New/Deeper/a.txt"));
        Assert.IsFalse(_server.Has($"{Home}/{upload}"));
    }

    [TestMethod]
    public async Task APartAtAnotherOffsetIsToldWhereTheUploadIs()
    {
        await using var storage = Open();
        var upload = await storage.BeginUploadAsync("a.txt", 6, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("abc"), Token);

        var wrong = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.AppendUploadAsync(upload, 0, Bytes("abc"), Token)
        );
        var early = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.FinishUploadAsync(upload, new("a.txt", 6, RemoteConflict.Fail), Token)
        );
        var forged = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.AppendUploadAsync("../etc/passwd", 0, Bytes("x"), Token)
        );

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)3), (wrong.Kind, wrong.Offset));
        Assert.AreEqual(RemoteErrorKind.Refused, early.Kind);
        Assert.AreEqual(RemoteErrorKind.NotFound, forged.Kind);
    }

    [TestMethod]
    public async Task AnUploadOntoATakenNameKeepsBothReplacesOrIsRefused()
    {
        _server.File($"{Home}/a.txt", "old");
        await using var storage = Open();

        var both = await UploadAsync(storage, "a.txt", "two", RemoteConflict.KeepBoth);
        var replaced = await UploadAsync(storage, "a.txt", "new", RemoteConflict.Replace);
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            UploadAsync(storage, "a.txt", "no", RemoteConflict.Fail)
        );

        Assert.AreEqual("a (2).txt", both.Name);
        Assert.AreEqual(("new", "two"), (_server.Text($"{Home}/a.txt"), _server.Text($"{Home}/a (2).txt")));
        Assert.AreEqual(("a.txt", RemoteErrorKind.Exists), (replaced.Path, refused.Kind));
    }

    [TestMethod]
    public async Task FoldersAreMadeAndATakenNameRefused()
    {
        await using var storage = Open();

        var made = await storage.CreateFolderAsync("Trips", Token);
        var taken = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CreateFolderAsync("Trips", Token)
        );

        Assert.AreEqual(("Trips", true), (made.Path, made.IsFolder));
        Assert.AreEqual(RemoteErrorKind.Exists, taken.Kind);
    }

    [TestMethod]
    public async Task MovesAndRenamesPlaceTheirNames()
    {
        _server.File($"{Home}/a.txt", "a");
        _server.File($"{Home}/Trips/a.txt", "there");
        _server.File($"{Home}/b.txt", "b");
        await using var storage = Open();

        var both = await storage.MoveAsync("a.txt", "Trips/a.txt", RemoteConflict.KeepBoth, Token);
        var replaced = await storage.MoveAsync("b.txt", "Trips/a.txt", RemoteConflict.Replace, Token);
        var renamed = await storage.MoveAsync("Trips", "trips", RemoteConflict.Fail, Token);
        var into = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("trips", "trips/Inner", RemoteConflict.Fail, Token)
        );

        Assert.AreEqual(("Trips/a (2).txt", "Trips/a.txt", "trips"), (both.Path, replaced.Path, renamed.Path));
        Assert.AreEqual(("b", "a"), (_server.Text($"{Home}/trips/a.txt"), _server.Text($"{Home}/trips/a (2).txt")));
        Assert.AreEqual(RemoteErrorKind.Refused, into.Kind);
    }

    [TestMethod]
    public async Task ADeleteTakesAFolderTreeAndLinksAsLinks()
    {
        _server.File($"{Home}/Old/a.txt");
        _server.File($"{Home}/Old/Deeper/b.txt");
        _server.File("/srv/keep/c.txt", "kept");
        _server.Link($"{Home}/Old/Shared", "/srv/keep");
        await using var storage = Open();

        await storage.DeleteAsync("Old", Token);

        Assert.IsFalse(_server.Has($"{Home}/Old"));
        Assert.IsEmpty(_server.Below($"{Home}/Old"));
        Assert.AreEqual("kept", _server.Text("/srv/keep/c.txt"));
        var top = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("", Token));
        Assert.AreEqual(RemoteErrorKind.Refused, top.Kind);
    }

    [TestMethod]
    public async Task WhatAFileServerCantDoIsNotSupported()
    {
        _server.File($"{Home}/a.txt");
        await using var storage = Open();

        Func<Task>[] calls =
        [
            () => storage.CopyAsync("a.txt", "b.txt", RemoteConflict.Fail, Token),
            () => storage.ThumbnailAsync("a.txt", 256, Token),
            () => storage.ChangesAsync(null, Token),
        ];

        foreach (var call in calls)
        {
            var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(call);
            Assert.AreEqual(RemoteErrorKind.NotSupported, error.Kind);
        }
    }

    [TestMethod]
    public async Task TheSpaceIsTheServersWhenItTellsIt()
    {
        await using var storage = Open();

        Assert.IsNull(await storage.SpaceAsync(Token));
        _server.Space = new RemoteSpace(10, 100);
        Assert.AreEqual(new RemoteSpace(10, 100), await storage.SpaceAsync(Token));
    }

    [TestMethod]
    public async Task TheServersErrorsGoOnAsTheyAre()
    {
        _server.Failures[$"{Home}/locked"] = RemoteErrorKind.Refused;
        await using var storage = Open();

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.GetAsync("locked", Token));

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
    }

    [TestMethod]
    public async Task ATopAtTheServersRootMakesPathsFromTheRoot()
    {
        _server.File("/srv/a.txt", "a");
        await using var storage = new FileServerStorage(
            _ => Task.FromResult<IFileServerSession>(_server),
            "/",
            "srv",
            "SFTP server"
        );

        var item = await storage.GetAsync("a.txt", Token);

        Assert.AreEqual(("a.txt", (long?)1), (item!.Path, item.Size));
        Assert.Contains("get /srv/a.txt", _server.Calls);
    }

    private FileServerStorage Open(string rootPath = "") =>
        new(_ => Task.FromResult<IFileServerSession>(_server), Home, rootPath, "SFTP server");

    private async Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        string text,
        RemoteConflict conflict
    )
    {
        var upload = await storage.BeginUploadAsync(path, text.Length, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes(text), Token);
        return await storage.FinishUploadAsync(upload, new(path, text.Length, conflict), Token);
    }

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private async Task<string> TextAsync(RemoteContent content)
    {
        using var reader = new StreamReader(content.Stream);
        return await reader.ReadToEndAsync(Token);
    }
}
