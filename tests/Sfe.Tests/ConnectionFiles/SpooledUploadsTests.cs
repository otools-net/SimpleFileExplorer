using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Uploading;

namespace Otools.Net.Sfe.Tests.ConnectionFiles;

/// <summary>
/// <see cref="SpooledUploads"/>: the parts of an upload kept in one file of the server, in order, until all are
/// there; ids that are not one; files left idle removed.
/// </summary>
[TestClass]
public sealed class SpooledUploadsTests
{
    private string _folder = null!;
    private SpooledUploads _spools = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _spools = new SpooledUploads(_folder);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    [TestMethod]
    public async Task PartsAreKeptInOrderUntilAllAreThere()
    {
        var id = _spools.Begin(5);

        await _spools.AppendAsync(id, 0, Bytes("abc"), Token);
        var wrong = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _spools.AppendAsync(id, 5, Bytes("x"), Token)
        );
        var early = Assert.ThrowsExactly<RemoteStorageException>(() => _spools.OpenRead(id, 5));
        await _spools.AppendAsync(id, 3, Bytes("de"), Token);
        string held;
        await using (var file = _spools.OpenRead(id, 5))
            held = await new StreamReader(file).ReadToEndAsync(Token);
        _spools.Remove(id);

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)3), (wrong.Kind, wrong.Offset));
        Assert.AreEqual(RemoteErrorKind.Refused, early.Kind);
        Assert.AreEqual("abcde", held);
        Assert.IsEmpty(Directory.GetFiles(_folder));
    }

    [TestMethod]
    [DataRow("../../etc/passwd")]
    [DataRow("0123456789ABCDEF0123456789ABCDEF")]
    [DataRow("missing")]
    public async Task AnIdThatIsNotAnUploadsIsNotFound(string id)
    {
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _spools.AppendAsync(id, 0, Bytes("x"), Token)
        );

        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
    }

    [TestMethod]
    public void AnUploadLeftIdleIsRemovedWhenAnotherStarts()
    {
        var old = _spools.Begin(1);
        File.SetLastWriteTimeUtc(Path.Combine(_folder, old + ".part"), DateTime.UtcNow.AddHours(-25));

        var fresh = _spools.Begin(1);

        Assert.AreEqual(fresh + ".part", Path.GetFileName(Directory.GetFiles(_folder).Single()));
    }

    [TestMethod]
    public void AnUploadLargerThanTheDiskIsRefusedAtOnce()
    {
        var refused = Assert.ThrowsExactly<RemoteStorageException>(() => _spools.Begin(long.MaxValue));

        Assert.AreEqual(RemoteErrorKind.TooLarge, refused.Kind);
        Assert.IsEmpty(Directory.GetFiles(_folder));
    }

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));
}
