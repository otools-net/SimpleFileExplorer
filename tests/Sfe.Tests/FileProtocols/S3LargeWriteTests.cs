using System.Net;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="S3Storage"/>'s large writes against <see cref="FakeS3"/>, with <see cref="S3Limits"/> made small: files
/// sent in parts, objects copied in ranges, folders too large to move refused before anything changes, and what is
/// undone after a failure.
/// </summary>
[TestClass]
public sealed class S3LargeWriteTests
{
    private static readonly S3Limits Small = new()
    {
        MultipartFrom = 10,
        MinPart = 4,
        MaxParts = 3,
        CopyMultipartFrom = 6,
        CopyPart = 4,
        TreeItems = 3,
        DeleteItems = 4,
    };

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
    }

    [TestCleanup]
    public void Cleanup()
    {
        _s3.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    private IRemoteStorage Open() => _provider.Open(FakeS3.Credentials(), "", new ConnectionOptions(), Small);

    [TestMethod]
    public async Task ALargeFileIsSentInPartsSizedToFitTheMostParts()
    {
        await using var storage = Open();
        var bytes = Enumerable.Range(0, 17).Select(i => (byte)i).ToArray();

        var upload = await storage.BeginUploadAsync("big.bin", bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes, 0, 5), Token);
        await storage.AppendUploadAsync(upload, 5, new MemoryStream(bytes, 5, 12), Token);
        var item = await storage.FinishUploadAsync(upload, new("big.bin", 17, RemoteConflict.Fail), Token);

        Assert.AreEqual(17, item.Size);
        CollectionAssert.AreEqual(bytes, _s3.BytesOf("big.bin"));
        // 17 bytes in at most 3 parts: 6, 6 and 5 (the smallest part being 4).
        var parts = _s3.Sent(HttpMethod.Put).Where(r => r.RequestUri!.Query.Contains("partNumber")).ToList();
        Assert.HasCount(3, parts);
        Assert.AreEqual(0, _s3.OpenUploads);
    }

    [TestMethod]
    public async Task APartTheServiceFailsOnIsSentAgainOnceThenTheUploadIsGivenUp()
    {
        await using var storage = Open();
        var upload = await storage.BeginUploadAsync("big.bin", 12, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(new byte[12]), Token);

        _s3.Failures["big.bin"] = PartFailing(times: 2);
        var given = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.FinishUploadAsync(upload, new("big.bin", 12, RemoteConflict.Fail), Token)
        );
        _s3.Failures.Clear();
        var item = await storage.FinishUploadAsync(upload, new("big.bin", 12, RemoteConflict.Fail), Token);

        Assert.AreEqual(RemoteErrorKind.Unavailable, given.Kind);
        Assert.AreEqual(0, _s3.OpenUploads, "the upload given up was aborted");
        Assert.AreEqual(12, item.Size, "the spool file stays until the object is made: finished again");
    }

    [TestMethod]
    public async Task AnObjectOverTheCopyLimitIsCopiedInRanges()
    {
        _s3.MaxCopy = Small.CopyMultipartFrom;
        _s3.Put("big.bin", [.. Enumerable.Range(0, 10).Select(i => (byte)i)]).File("small.txt", "abc");
        await using var storage = Open();

        await storage.CopyAsync("big.bin", "copy.bin", RemoteConflict.Fail, Token);
        await storage.MoveAsync("small.txt", "moved.txt", RemoteConflict.Fail, Token);

        CollectionAssert.AreEqual(_s3.BytesOf("big.bin"), _s3.BytesOf("copy.bin"));
        Assert.AreEqual(("abc", false), (_s3.Text("moved.txt"), _s3.Has("small.txt")));
        var ranges = _s3.Sent(HttpMethod.Put)
            .Select(r => r.Headers.TryGetValues("x-amz-copy-source-range", out var v) ? v.Single() : null)
            .OfType<string>();
        CollectionAssert.AreEqual(new[] { "bytes=0-3", "bytes=4-7", "bytes=8-9" }, ranges.ToArray());
    }

    [TestMethod]
    public async Task AFolderOfMoreItemsThanTheBoundIsRefusedBeforeAnythingChanges()
    {
        _s3.File("Big/1").File("Big/2").File("Big/3").File("Big/sub/4").File("Big/sub/5");
        await using var storage = Open();
        var keys = _s3.Keys.ToList();

        var move = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("Big", "Bigger", RemoteConflict.Fail, Token)
        );
        var delete = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("Big", Token));
        await storage.DeleteAsync("Big/sub", Token);

        Assert.AreEqual((RemoteErrorKind.Refused, RemoteErrorKind.Refused), (move.Kind, delete.Kind));
        StringAssert.Contains(move.Message, "more than 3 items");
        CollectionAssert.AreEqual(new[] { "Big/1", "Big/2", "Big/3" }, _s3.Keys.ToArray());
        Assert.IsGreaterThan(_s3.Keys.Count, keys.Count);
        Assert.IsEmpty(_s3.Sent(HttpMethod.Put));
    }

    [TestMethod]
    public async Task ACopyOfAFolderFailingHalfwayDeletesWhatItMade()
    {
        _s3.File("Trip/1", "1").File("Trip/2", "2").File("Trip/3", "3");
        _s3.Failures["Copy/2"] = () => FakeS3.Error(HttpStatusCode.Forbidden, "AccessDenied");
        await using var storage = Open();

        var failure = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CopyAsync("Trip", "Copy", RemoteConflict.Fail, Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, failure.Kind);
        Assert.IsFalse(_s3.Keys.Any(k => k.StartsWith("Copy/", StringComparison.Ordinal)));
        Assert.AreEqual(3, _s3.Keys.Count(k => k.StartsWith("Trip/", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ACopyMadeWhileTheFolderCopyFailsIsDeletedToo()
    {
        // Copy/1 is made, but its answer comes only once the failure of Copy/2 has called the other copies off.
        _s3.File("Trip/1", "1").File("Trip/2", "2");
        _s3.Failures["Copy/2"] = () => FakeS3.Error(HttpStatusCode.Forbidden, "AccessDenied");
        _s3.Held["Copy/1"] = token => Task.Delay(Timeout.Infinite, token);
        await using var storage = Open();

        await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CopyAsync("Trip", "Copy", RemoteConflict.Fail, Token)
        );

        Assert.IsFalse(_s3.Has("Copy/1"));
        Assert.AreEqual(2, _s3.Keys.Count(k => k.StartsWith("Trip/", StringComparison.Ordinal)));
    }

    /// <summary>Fails the requests on a key's parts <paramref name="times"/> times, then lets them through.</summary>
    private Func<HttpResponseMessage?> PartFailing(int times)
    {
        var left = times;
        return () =>
        {
            var last = _s3.Requests[^1].RequestUri!.Query;
            if (!last.Contains("partNumber", StringComparison.Ordinal) || left-- <= 0)
                return null;
            return FakeS3.Error(HttpStatusCode.InternalServerError, "InternalError");
        };
    }
}
