using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Api;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileManagement;

/// <summary>Resumable uploads in Core (<see cref="Uploads"/>).</summary>
[TestClass]
public sealed class UploadsTests
{
    private static readonly FileActor Me = new(7, "tester");
    private static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);

    private TestLibrary _library = null!;
    private CoreServices _services = null!;
    private readonly WarningLog _log = new();

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;
    private Uploads Uploads => _services.Get<Uploads>();
    private UploadChunks Chunks => _services.Get<UploadChunks>();
    private UploadFinisher Finisher => _services.Get<UploadFinisher>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library, InTheLibrary, _log.AddTo);
    }

    /// <summary>The work folder at the library's root (the server's by default): the tests look into it.</summary>
    private static void InTheLibrary(IDictionary<string, string?> settings) =>
        settings["Sfe:Files:WorkFolder"] = "Library";

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AFileSentInChunksLandsInItsFolderIndexedWithItsDate()
    {
        var content = Bytes(300_000);
        var modified = new DateTimeOffset(2020, 5, 17, 10, 30, 0, TimeSpan.Zero);
        var upload = await StartAsync(new UploadStart("Media", "new clip.mp4", content.Length, modified));

        Assert.AreEqual(FileOperationStatus.Done, (await SendAsync(upload.Id, content, 0, 100_000)).Status);
        var second = await SendAsync(upload.Id, content, 100_000, 200_000);
        Assert.AreEqual(300_000, second.Upload!.Received);
        Assert.IsTrue(
            File.Exists(Path.Combine(_library.Root, ".sfe", "uploads", upload.Id + ".part")),
            "Kept in the work folder until finished"
        );
        var done = await Finisher.FinishAsync(upload.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Done, done.Status, done.Message);
        Assert.AreEqual("Media/new clip.mp4", done.Item!.Path);
        CollectionAssert.AreEqual(
            content,
            await File.ReadAllBytesAsync(_library.FullPath("Media/new clip.mp4"), Token)
        );
        Assert.AreEqual(modified.UtcDateTime, File.GetLastWriteTimeUtc(_library.FullPath("Media/new clip.mp4")));
        Assert.IsEmpty(Uploads.List(null, all: true));
        Assert.IsFalse(File.Exists(Path.Combine(_library.Root, ".sfe", "uploads", upload.Id + ".part")));
        await using var db = await _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(Token);
        Assert.IsTrue(
            await db.Files.AnyAsync(f => f.FullName == _library.FullPath("Media/new clip.mp4"), Token),
            "Indexed at once"
        );
    }

    [TestMethod]
    public async Task AChunkAtAnotherOffsetIsRefusedWithWhatTheServerHas()
    {
        var content = Bytes(1000);
        var upload = await StartAsync(new UploadStart("", "a.bin", content.Length));
        await SendAsync(upload.Id, content, 0, 400);

        var again = await SendAsync(upload.Id, content, 0, 400);
        var gap = await SendAsync(upload.Id, content, 600, 400);
        var tooMuch = await Chunks.AppendAsync(upload.Id, 400, new MemoryStream(new byte[700]), Token);
        var early = await Finisher.FinishAsync(upload.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Conflict, again.Status, "A reply lost: resend from the server's offset");
        Assert.AreEqual(400, again.Upload!.Received);
        Assert.AreEqual(FileOperationStatus.Conflict, gap.Status);
        Assert.AreEqual(FileOperationStatus.Invalid, tooMuch.Status);
        Assert.AreEqual(
            400,
            new FileInfo(Path.Combine(_library.Root, ".sfe", "uploads", upload.Id + ".part")).Length,
            "Nothing of a refused chunk stays"
        );
        Assert.AreEqual(FileOperationStatus.Invalid, early.Status);
    }

    [TestMethod]
    public async Task UnfinishedUploadsSurviveARestartAndGoOn()
    {
        var content = Bytes(5000);
        var upload = await StartAsync(new UploadStart("ChildDir", "resumed.bin", content.Length));
        await SendAsync(upload.Id, content, 0, 2000);

        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, InTheLibrary, _log.AddTo);
        var listed = Uploads.List(Me.AccountId).Single();
        await SendAsync(upload.Id, content, 2000, 3000);
        var done = await Finisher.FinishAsync(upload.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);

        Assert.AreEqual(2000, listed.Received);
        Assert.AreEqual("resumed.bin", listed.Name);
        Assert.AreEqual(FileOperationStatus.Done, done.Status, done.Message);
        CollectionAssert.AreEqual(
            content,
            await File.ReadAllBytesAsync(_library.FullPath("ChildDir/resumed.bin"), Token)
        );
    }

    [TestMethod]
    public async Task ANameTakenIsAskedThenReplacedSkippedOrKeptBoth()
    {
        _library.AddFile("ChildDir/x.txt", 5);
        async Task<FileOperationResult> UploadAsync(ConflictChoice choice, IUploadAccess? access = null)
        {
            var upload = await StartAsync(new UploadStart("ChildDir", "x.txt", 3));
            await SendAsync(upload.Id, [1, 2, 3], 0, 3);
            return await Finisher.FinishAsync(upload.Id, choice, Me, access ?? new FakeAccess(), Token);
        }

        var asked = await UploadAsync(ConflictChoice.Ask);
        var kept = await UploadAsync(ConflictChoice.KeepBoth);
        var refused = await UploadAsync(
            ConflictChoice.Replace,
            new FakeAccess { Refuse = (_, right) => right == Rights.DeleteFiles }
        );
        var replaced = await UploadAsync(ConflictChoice.Replace);
        var skipped = await UploadAsync(ConflictChoice.Skip);

        Assert.AreEqual(FileOperationStatus.Exists, asked.Status);
        Assert.AreEqual("ChildDir/x (2).txt", kept.Item!.Path);
        Assert.AreEqual(FileOperationStatus.Forbidden, refused.Status);
        Assert.AreEqual(FileOperationStatus.Done, replaced.Status, replaced.Message);
        Assert.AreEqual(3, new FileInfo(_library.FullPath("ChildDir/x.txt")).Length);
        Assert.AreEqual(
            "ChildDir/x.txt",
            (await _services.Get<TrashListing>().ListAsync(null, null, _ => true, Token)).Items.Single().Path,
            "The file replaced is in the trash"
        );
        Assert.AreEqual(FileOperationStatus.Skipped, skipped.Status);
        Assert.HasCount(
            2,
            Uploads.List(null, all: true),
            "Asked and refused ones wait for another answer; skipped is removed"
        );
    }

    [TestMethod]
    public async Task AFolderUploadMakesItsFoldersWhereThePersonMay()
    {
        var upload = await StartAsync(new UploadStart("Media", "Trip/Day 1/a.jpg", 2));
        await SendAsync(upload.Id, [1, 2], 0, 2);
        var done = await Finisher.FinishAsync(upload.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Done, done.Status, done.Message);
        Assert.IsTrue(File.Exists(_library.FullPath("Media/Trip/Day 1/a.jpg")));

        var refused = await Uploads.StartAsync(
            new UploadStart("Media", "Private/b.jpg", 2),
            Me,
            new FakeAccess { Refuse = (path, right) => right == Rights.UploadFiles && path == "Media/Private" },
            Token
        );
        Assert.AreEqual(FileOperationStatus.Forbidden, refused.Status);
    }

    [TestMethod]
    [DataRow("../escape.txt")]
    [DataRow("Trip/../../escape.txt")]
    [DataRow("..")]
    [DataRow("a/./b.txt")]
    [DataRow("")]
    [DataRow("bad|name.txt")]
    public async Task NamesThatWouldEscapeOrCantBeUsedAreRefused(string name)
    {
        var result = await Uploads.StartAsync(new UploadStart("Media", name, 1), Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Invalid, result.Status, name);
        Assert.IsFalse(File.Exists(Path.Combine(_library.BasePath, "escape.txt")));
    }

    [TestMethod]
    public async Task TheWorkFolderHiddenFoldersAndMissingFoldersAreRefused()
    {
        var work = await Uploads.StartAsync(new UploadStart(".sfe", "a.txt", 1), Me, new FakeAccess(), Token);
        var reserved = await Uploads.StartAsync(new UploadStart("", ".sfe/a.txt", 1), Me, new FakeAccess(), Token);
        var hidden = await Uploads.StartAsync(
            new UploadStart("SpecialDir", "a.txt", 1),
            Me,
            new FakeAccess { Refuse = (path, _) => path == "SpecialDir" },
            Token
        );
        var missing = await Uploads.StartAsync(new UploadStart("Nowhere", "a.txt", 1), Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.NotFound, work.Status);
        Assert.AreEqual(FileOperationStatus.Invalid, reserved.Status);
        Assert.AreEqual(FileOperationStatus.NotFound, hidden.Status, "Nothing tells what one may not see");
        Assert.AreEqual(FileOperationStatus.NotFound, missing.Status);
    }

    [TestMethod]
    public async Task TheLargestSizeAndTheFreeSpaceAreKept()
    {
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(
            _library,
            s =>
            {
                InTheLibrary(s);
                s["Sfe:Files:Uploads:MaxFileSizeMegabytes"] = "1";
            },
            _log.AddTo
        );

        var tooLarge = await Uploads.StartAsync(
            new UploadStart("Media", "big.bin", 2 * 1024 * 1024),
            Me,
            new FakeAccess(),
            Token
        );
        var fits = await Uploads.StartAsync(new UploadStart("Media", "small.bin", 1024), Me, new FakeAccess(), Token);
        var noRoom = await Uploads.StartAsync(
            new UploadStart("Media", "huge.bin", long.MaxValue / 2),
            Me,
            new FakeAccess(),
            Token
        );

        Assert.AreEqual(FileOperationStatus.Invalid, tooLarge.Status);
        StringAssert.Contains(tooLarge.Message, "1 MB");
        Assert.AreEqual(FileOperationStatus.Done, fits.Status);
        Assert.AreEqual(FileOperationStatus.Invalid, noRoom.Status, "Larger than the limit too");
    }

    [TestMethod]
    public async Task AnUploadLargerThanTheFreeSpaceIsRefused()
    {
        var noRoom = await Uploads.StartAsync(
            new UploadStart("Media", "huge.bin", long.MaxValue / 2),
            Me,
            new FakeAccess(),
            Token
        );

        Assert.AreEqual(FileOperationStatus.Failed, noRoom.Status);
        StringAssert.Contains(noRoom.Message, "MB free");
    }

    [TestMethod]
    public async Task CancelledAndAbandonedUploadsLeaveNothing()
    {
        var cancelled = await StartAsync(new UploadStart("", "a.bin", 10));
        var abandoned = await StartAsync(new UploadStart("", "b.bin", 10));
        await SendAsync(abandoned.Id, Bytes(10), 0, 5);

        Assert.IsTrue(Uploads.Cancel(cancelled.Id, Me));
        Assert.AreEqual(0, Uploads.RemoveAbandoned(DateTimeOffset.UtcNow.AddHours(47)));
        Assert.AreEqual(1, Uploads.RemoveAbandoned(DateTimeOffset.UtcNow.AddHours(49)));

        Assert.IsEmpty(Uploads.List(null, all: true));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_library.Root, ".sfe", "uploads")));
    }

    [TestMethod]
    public async Task AChunkNotMatchingItsDigestIsDroppedAndSentAgain()
    {
        var content = Bytes(3000);
        var upload = await StartAsync(new UploadStart("", "checked.bin", content.Length));
        var other = Bytes(1000).Reverse().ToArray();

        var first = await SendAsync(upload.Id, content, 0, 1000, Digest(content, 0, 1000));
        var damaged = await SendAsync(upload.Id, content, 1000, 1000, Digest(other, 0, 1000));
        var again = await SendAsync(upload.Id, content, 1000, 1000, Digest(content, 1000, 1000));
        var withoutDigest = await SendAsync(upload.Id, content, 2000, 1000);
        var done = await Finisher.FinishAsync(upload.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Done, first.Status, first.Message);
        Assert.IsTrue(damaged.Damaged);
        Assert.AreEqual(1000, damaged.Upload!.Received, "Nothing of the damaged chunk counts");
        Assert.AreEqual(2000, again.Upload!.Received);
        Assert.AreEqual(3000, withoutDigest.Upload!.Received, "A chunk without a digest is taken as before");
        Assert.AreEqual(FileOperationStatus.Done, done.Status, done.Message);
        CollectionAssert.AreEqual(content, await File.ReadAllBytesAsync(_library.FullPath("checked.bin"), Token));
    }

    [TestMethod]
    public async Task AnUploadBusyWithAChunkIsNotSweptAway()
    {
        var upload = await StartAsync(new UploadStart("", "slow.bin", 10));
        var pipe = new Pipe();

        var append = Chunks.AppendAsync(upload.Id, 0, pipe.Reader.AsStream(), Token);
        var removedMeanwhile = Uploads.RemoveAbandoned(DateTimeOffset.UtcNow.AddHours(49));
        await pipe.Writer.WriteAsync(Bytes(10), Token);
        await pipe.Writer.CompleteAsync();
        var appended = await append;

        Assert.AreEqual(0, removedMeanwhile);
        Assert.AreEqual(FileOperationStatus.Done, appended.Status, appended.Message);
        Assert.AreEqual(10, Uploads.Find(upload.Id)!.Received);
    }

    [TestMethod]
    public async Task TheSweepWorkerRemovesAbandonedUploadsWithoutAnyoneListingThem()
    {
        var upload = await StartAsync(new UploadStart("", "left.bin", 10));
        var record = Path.Combine(_library.Root, ".sfe", "uploads", upload.Id + ".json");
        var stale = upload with { LastActivity = DateTimeOffset.UtcNow.AddDays(-3) };
        await File.WriteAllTextAsync(record, JsonSerializer.Serialize(stale, JsonWeb), Token);
        // A server stopped with the upload unfinished and started again days later.
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(_library, InTheLibrary, _log.AddTo);

        using var worker = new UploadSweepWorker(Uploads, NullLogger<UploadSweepWorker>.Instance);
        await worker.StartAsync(Token);
        // ExecuteAsync runs apart from StartAsync (.NET 10): its first sweep comes soon after.
        for (var wait = 0; wait < 200 && Uploads.Find(upload.Id) is not null; wait++)
            await Task.Delay(50, Token);
        await worker.StopAsync(Token);

        Assert.IsNull(Uploads.Find(upload.Id));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_library.Root, ".sfe", "uploads")));
    }

    [TestMethod]
    public async Task ANegativeSizeAndTooManyUnfinishedUploadsAreRefusedAtTheStart()
    {
        var negative = await Uploads.StartAsync(new UploadStart("Media", "a.bin", -1), Me, new FakeAccess(), Token);
        for (var i = 0; i < Uploads.MaxPerOwner; i++)
            await StartAsync(new UploadStart("Media", $"f{i}.bin", 1));
        var tooMany = await Uploads.StartAsync(
            new UploadStart("Media", "one more.bin", 1),
            Me,
            new FakeAccess(),
            Token
        );
        var someoneElse = await Uploads.StartAsync(
            new UploadStart("Media", "theirs.bin", 1),
            new FileActor(8, "other"),
            new FakeAccess(),
            Token
        );

        Assert.AreEqual(FileOperationStatus.Invalid, negative.Status);
        Assert.AreEqual(FileOperationStatus.Conflict, tooMany.Status);
        StringAssert.Contains(tooMany.Message, $"{Uploads.MaxPerOwner} unfinished uploads");
        Assert.AreEqual(FileOperationStatus.Done, someoneElse.Status, "Counted per person");
    }

    [TestMethod]
    public async Task AtTheFinishAMissingUploadIsNotFoundAndAccessIsCheckedAgain()
    {
        var upload = await ReceivedAsync(new UploadStart("Media", "late.bin", 2));

        var missing = await Finisher.FinishAsync("nothere", ConflictChoice.Ask, Me, new FakeAccess(), Token);
        var refused = await Finisher.FinishAsync(
            upload.Id,
            ConflictChoice.Ask,
            Me,
            new FakeAccess { Refuse = (_, right) => right == Rights.UploadFiles },
            Token
        );

        Assert.AreEqual(FileOperationStatus.NotFound, missing.Status);
        Assert.AreEqual(FileOperationStatus.Forbidden, refused.Status, "Her access changed since the start");
        Assert.IsFalse(File.Exists(_library.FullPath("Media/late.bin")));
        Assert.HasCount(1, Uploads.List(null, all: true), "It waits for another finish");
    }

    [TestMethod]
    public async Task AtTheFinishAFileOnTheWayOrAFolderOfTheNameIsNotReplaced()
    {
        var throughFile = await ReceivedAsync(new UploadStart("Media", "Trip/a.jpg", 2));
        _library.AddFile("Media/Trip", 1);
        var overFolder = await ReceivedAsync(new UploadStart("", "ChildDir", 2));

        var fileOnTheWay = await Finisher.FinishAsync(
            throughFile.Id,
            ConflictChoice.KeepBoth,
            Me,
            new FakeAccess(),
            Token
        );
        var folderKept = await Finisher.FinishAsync(overFolder.Id, ConflictChoice.Replace, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Exists, fileOnTheWay.Status);
        StringAssert.Contains(fileOnTheWay.Message, "file named “Trip” where its folder would go");
        Assert.AreEqual(FileOperationStatus.Exists, folderKept.Status);
        StringAssert.Contains(folderKept.Message, "already a file or folder named “ChildDir”");
        Assert.IsTrue(Directory.Exists(_library.FullPath("ChildDir")));
        Assert.HasCount(2, Uploads.List(null, all: true));
    }

    [TestMethod]
    public async Task WithDeletesForGoodTheFileReplacedIsDeletedAndNeedsThatRight()
    {
        await _services.DisposeAsync();
        _services = await CoreServices.CreateAsync(
            _library,
            s =>
            {
                InTheLibrary(s);
                s["Sfe:Files:DeletePermanently"] = "true";
            },
            _log.AddTo
        );
        _library.AddFile("ChildDir/x.txt", 5);
        var upload = await ReceivedAsync(new UploadStart("ChildDir", "x.txt", 2));

        var refused = await Finisher.FinishAsync(
            upload.Id,
            ConflictChoice.Replace,
            Me,
            new FakeAccess { Refuse = (_, right) => right == Rights.DeletePermanently },
            Token
        );
        var replaced = await Finisher.FinishAsync(upload.Id, ConflictChoice.Replace, Me, new FakeAccess(), Token);

        Assert.AreEqual(FileOperationStatus.Forbidden, refused.Status);
        Assert.AreEqual(FileOperationStatus.Done, replaced.Status, replaced.Message);
        Assert.AreEqual(2, new FileInfo(_library.FullPath("ChildDir/x.txt")).Length);
        Assert.IsEmpty((await _services.Get<TrashListing>().ListAsync(null, null, _ => true, Token)).Items);
    }

    [TestMethod]
    public async Task AScanRunningOverTheFolderRefusesTheFinishAndTheUploadWaits()
    {
        _library.AddFile("ChildDir/x.txt", 5);
        var replacing = await ReceivedAsync(new UploadStart("ChildDir", "x.txt", 2));
        var landing = await ReceivedAsync(new UploadStart("ChildDir", "new.txt", 2));
        var scans = _services.Get<ScanCoordinator>();
        var operation = scans.TryBeginOperation(_library.FullPath("Media"))!;
        Assert.IsTrue(scans.TryStart(""));

        var replace = await Finisher.FinishAsync(replacing.Id, ConflictChoice.Replace, Me, new FakeAccess(), Token);
        var land = await Finisher.FinishAsync(landing.Id, ConflictChoice.Ask, Me, new FakeAccess(), Token);
        operation.Dispose();
        await scans.Completion!;

        Assert.AreEqual(FileOperationStatus.ScanRunning, replace.Status);
        Assert.AreEqual(FileOperationStatus.ScanRunning, land.Status);
        Assert.AreEqual(5, new FileInfo(_library.FullPath("ChildDir/x.txt")).Length);
        Assert.IsFalse(File.Exists(_library.FullPath("ChildDir/new.txt")));
        Assert.HasCount(2, Uploads.List(null, all: true));
    }

    /// <summary>An upload started and sent whole, not finished.</summary>
    private async Task<UploadInfo> ReceivedAsync(UploadStart start)
    {
        var upload = await StartAsync(start);
        var sent = await SendAsync(upload.Id, Bytes((int)start.Size), 0, (int)start.Size);
        Assert.AreEqual(FileOperationStatus.Done, sent.Status, sent.Message);
        return upload;
    }

    private async Task<UploadInfo> StartAsync(UploadStart start)
    {
        var started = await Uploads.StartAsync(start, Me, new FakeAccess(), Token);
        Assert.AreEqual(FileOperationStatus.Done, started.Status, started.Message);
        return started.Upload!;
    }

    private Task<UploadChunkResult> SendAsync(
        string id,
        byte[] content,
        int offset,
        int count,
        byte[]? sha256 = null
    ) => Chunks.AppendAsync(id, offset, new MemoryStream(content, offset, count), Token, sha256);

    private static byte[] Digest(byte[] content, int offset, int count) =>
        SHA256.HashData(content.AsSpan(offset, count));

    private static byte[] Bytes(int count) => [.. Enumerable.Range(0, count).Select(i => (byte)(i * 7))];

    /// <summary>Everything allowed but what <see cref="Refuse"/> says.</summary>
    private sealed class FakeAccess : IUploadAccess
    {
        public Func<string, string, bool> Refuse { get; init; } = (_, _) => false;

        public Task<bool> MayAsync(string path, string right) => Task.FromResult(!Refuse(path, right));

        public bool IsProtected(string fullPath) =>
            fullPath.Contains($"{Path.DirectorySeparatorChar}.sfe", StringComparison.Ordinal);
    }
}
