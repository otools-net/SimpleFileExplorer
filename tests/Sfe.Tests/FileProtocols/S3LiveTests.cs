using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;
using static Otools.Net.Sfe.Tests.Infrastructure.Connections.LiveS3Server;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="S3Provider"/> against a real S3 service: inconclusive unless <c>SFE_TEST_S3_ADDRESS</c> names one
/// (<see cref="LiveS3Server"/>). <c>agents/tools/s3-check/run.sh</c> starts Garage and RustFS in Docker and runs these
/// against each. Each test works in a folder of its own, removed after; files of a few bytes to 11 MB (parts of 5 MB,
/// S3's smallest), no load.
/// </summary>
[TestClass]
[TestCategory("LiveS3")]
[DoNotParallelize]
public sealed class S3LiveTests
{
    private const int Mebibyte = 1024 * 1024;

    /// <summary>Parts as small as S3 takes, so an 11 MB file goes in three and is copied in three ranges.</summary>
    private static readonly S3Limits Small = new()
    {
        MultipartFrom = 6 * Mebibyte,
        MinPart = 5 * Mebibyte,
        CopyMultipartFrom = 6 * Mebibyte,
        CopyPart = 5 * Mebibyte,
    };

    private string _spools = null!;
    private S3Provider _provider = null!;
    private string _folder = null!;
    private string _credentials = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Address))
            Assert.Inconclusive("Set SFE_TEST_S3_ADDRESS (agents/tools/s3-check/run.sh) to run these.");
        await EnsureBucketAsync(Token);
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = Provider(_spools);
        _credentials = (await _provider.BeginSignInAsync(Start(SecretKey), Token)).Grant!.Credentials;
        _folder = $"sfe-live-{Guid.NewGuid():N}";
        await using var top = _provider.Open(_credentials, "", new ConnectionOptions());
        await top.CreateFolderAsync(_folder, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (_credentials is null)
            return;
        await using (var top = _provider.Open(_credentials, "", new ConnectionOptions()))
            await top.DeleteAsync(_folder, CancellationToken.None);
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task AWrongSecretIsRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(SecretKey + "x"), Token)
        );

        // AWS and MinIO's kind tell a wrong key apart (SignatureDoesNotMatch); Garage answers AccessDenied.
        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        Assert.StartsWith("The storage refused", refused.Message);
        TestContext.WriteLine(refused.Message);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreMadeListedAndFound()
    {
        await using var storage = Open();
        string[] names = ["A b#c", "50% été?", "emoji 🎞", "x+y=z&w", "semi;colon,comma"];

        foreach (var name in names)
            await storage.CreateFolderAsync(name, Token);
        await UploadAsync(storage, "A b#c/50% file+.txt", "hello");
        var listed = (await storage.ListAsync("", null, Token)).Items.Select(i => i.Name).Order().ToArray();
        var inside = (await storage.ListAsync("A b#c", null, Token)).Items.Single();

        CollectionAssert.AreEqual(names.Order().ToArray(), listed);
        Assert.AreEqual(("A b#c/50% file+.txt", (long?)5, false), (inside.Path, inside.Size, inside.IsFolder));
        Assert.IsNotNull(inside.Modified);
        Assert.IsTrue((await storage.GetAsync("emoji 🎞", Token))!.IsFolder);
        Assert.IsNull(await storage.GetAsync("none", Token));
        var taken = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CreateFolderAsync("A b#c", Token)
        );
        Assert.AreEqual(RemoteErrorKind.Exists, taken.Kind);
    }

    [TestMethod]
    public async Task ALargeFileIsSentInPartsReadInPartAndCopiedInRanges()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Deep", Token);
        var bytes = new byte[11 * Mebibyte];
        new Random(6).NextBytes(bytes);

        var upload = await storage.BeginUploadAsync("Deep/big.bin", bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes, 0, 1_000_000), Token);
        await storage.AppendUploadAsync(
            upload,
            1_000_000,
            new MemoryStream(bytes, 1_000_000, bytes.Length - 1_000_000),
            Token
        );
        var item = await storage.FinishUploadAsync(
            upload,
            new("Deep/big.bin", bytes.Length, RemoteConflict.Fail),
            Token
        );
        var copy = await storage.CopyAsync("Deep/big.bin", "Deep/copy.bin", RemoteConflict.Fail, Token);
        await using var part = await storage.OpenReadAsync("Deep/big.bin", new RemoteRange(10, 19), Token);

        Assert.AreEqual(bytes.Length, item.Size);
        CollectionAssert.AreEqual(bytes, await BytesAsync(storage, "Deep/big.bin"));
        CollectionAssert.AreEqual(bytes, await BytesAsync(storage, "Deep/copy.bin"));
        Assert.AreEqual((10L, 19L), (part.Range!.From, part.Range.To!.Value));
        CollectionAssert.AreEqual(bytes[10..20], await ReadAsync(part));
        Assert.AreEqual((long?)bytes.Length, (await storage.GetAsync(copy.Path, Token))!.Size);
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
        Assert.IsNull(await storage.GetAsync("Trips", Token));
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
    public async Task DeletesAreForGoodAndAFolderLeftEmptyStays()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Gone", Token);
        await UploadAsync(storage, "Gone/x.txt", "x");
        await storage.CreateFolderAsync("Kept", Token);
        await UploadAsync(storage, "Kept/y.txt", "y");

        await storage.DeleteAsync("Gone", Token);
        await storage.DeleteAsync("Kept/y.txt", Token);
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("Gone", Token));

        Assert.IsNull(await storage.GetAsync("Gone", Token));
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
        Assert.IsTrue((await storage.GetAsync("Kept", Token))!.IsFolder);
        Assert.IsEmpty((await storage.ListAsync("Kept", null, Token)).Items);
        Assert.IsNull(await storage.SpaceAsync(Token));
    }

    private IRemoteStorage Open() => _provider.Open(_credentials, _folder, new ConnectionOptions(), Small);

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

    private async Task<string> TextAsync(IRemoteStorage storage, string path) =>
        Encoding.UTF8.GetString(await BytesAsync(storage, path));

    private async Task<byte[]> BytesAsync(IRemoteStorage storage, string path)
    {
        await using var content = await storage.OpenReadAsync(path, null, Token);
        return await ReadAsync(content);
    }

    private async Task<byte[]> ReadAsync(RemoteContent content)
    {
        using var bytes = new MemoryStream();
        await content.Stream.CopyToAsync(bytes, Token);
        return bytes.ToArray();
    }
}
