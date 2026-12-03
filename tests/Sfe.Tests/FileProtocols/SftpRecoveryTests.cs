using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// SFTP's sessions through <see cref="SftpProvider"/> over <see cref="FakeSftp"/>: kept and reused across storages
/// (requests), and a connection lost during an operation recovered on a new session: the operation tried once more,
/// a change done before the loss not done twice, a read going on where it stopped; the server's own errors and a
/// connection lost twice given up on.
/// </summary>
[TestClass]
public sealed class SftpRecoveryTests
{
    private const string Home = FakeFileServer.HomeFolder;

    private readonly FakeSftp _sftp = new();
    private SftpProvider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    private FakeFileServer Server => _sftp.Server;

    [TestInitialize]
    public void Initialize() => _provider = new SftpProvider(_sftp);

    [TestCleanup]
    public async Task CleanupAsync() => await _provider.DisposeAsync();

    [TestMethod]
    public async Task OneSessionServesStorageAfterStorageAndIsClosedWithTheProvider()
    {
        Server.File($"{Home}/a.txt", "a");

        for (var request = 0; request < 3; request++)
        {
            await using var storage = Open();
            await storage.ListAsync("", null, Token);
            await storage.GetAsync("a.txt", Token);
        }
        await _provider.DisposeAsync();

        Assert.HasCount(1, _sftp.Sessions);
        Assert.IsFalse(_sftp.Sessions[0].IsOpen);
    }

    [TestMethod]
    public async Task AnotherConnectionsCredentialsGetASessionOfTheirOwn()
    {
        await using (var storage = Open())
            await storage.ListAsync("", null, Token);
        await using (var other = _provider.Open(FakeSftp.Credentials("/srv"), "", Options()))
            await other.GetAsync("", Token);

        Assert.HasCount(2, _sftp.Sessions);
    }

    [TestMethod]
    public async Task AListingWhoseConnectionIsLostIsDoneOnANewSession()
    {
        Server.File($"{Home}/a.txt", "a");
        await using var storage = Open();
        await storage.GetAsync("a.txt", Token);
        Server.DropBefore("list");

        var page = await storage.ListAsync("", null, Token);

        Assert.AreEqual("a.txt", page.Items.Single().Name);
        Assert.HasCount(2, _sftp.Sessions);
        Assert.IsFalse(_sftp.Sessions[0].IsOpen);
    }

    [TestMethod]
    public async Task ChangesDoneBeforeTheConnectionWasLostAreNotDoneTwice()
    {
        Server.File($"{Home}/a.txt", "a");
        Server.File($"{Home}/gone.txt", "g");
        await using var storage = Open();
        Server.DropAfter("rename");
        Server.DropAfter("mkdir");
        Server.DropAfter("rm");

        var moved = await storage.MoveAsync("a.txt", "b.txt", RemoteConflict.Fail, Token);
        var made = await storage.CreateFolderAsync("New", Token);
        await storage.DeleteAsync("gone.txt", Token);

        Assert.AreEqual(("b.txt", "a"), (moved.Path, Server.Text($"{Home}/b.txt")));
        Assert.IsTrue(made.IsFolder);
        Assert.IsFalse(Server.Has($"{Home}/gone.txt"));
        Assert.HasCount(4, _sftp.Sessions);
    }

    [TestMethod]
    public async Task AChangeLostBeforeItWasDoneIsDoneOnANewSession()
    {
        Server.File($"{Home}/a.txt", "a");
        await using var storage = Open();
        Server.DropBefore("rename");

        var moved = await storage.MoveAsync("a.txt", "b.txt", RemoteConflict.Fail, Token);

        Assert.AreEqual("b.txt", moved.Path);
        Assert.IsFalse(Server.Has($"{Home}/a.txt"));
    }

    [TestMethod]
    public async Task AReadGoesOnWhereItsConnectionWasLost()
    {
        Server.File($"{Home}/film.mp4", "0123456789abcdefghij");
        await using var storage = Open();
        Server.DropReadAfter(7);
        Server.DropReadAfter(5);

        await using var whole = await storage.OpenReadAsync("film.mp4", null, Token);
        await using var part = await storage.OpenReadAsync("film.mp4", new RemoteRange(10, 15), Token);

        Assert.AreEqual("0123456789abcdefghij", await TextAsync(whole));
        Assert.AreEqual("abcdef", await TextAsync(part));
        // The lost whole read opened a second session; the part read, lost too, went on on that one.
        Assert.HasCount(2, _sftp.Sessions);
    }

    [TestMethod]
    public async Task AConnectionLostAgainIsGivenUp()
    {
        await using var storage = Open();
        Server.DropBefore("list");
        Server.DropBefore("list");
        Server.DropBefore("get");
        Server.DropBefore("get");

        var lost = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ListAsync("", null, Token));

        Assert.AreEqual(RemoteErrorKind.Unavailable, lost.Kind);
    }

    [TestMethod]
    public async Task TheServersErrorsAreNotTriedAgainAndKeepTheSession()
    {
        Server.Failures[$"{Home}/locked"] = RemoteErrorKind.Refused;
        await using var storage = Open();

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.GetAsync("locked", Token));
        await storage.GetAsync("", Token);

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        Assert.HasCount(1, _sftp.Sessions);
        Assert.AreEqual(1, Server.Calls.Count(c => c == $"get {Home}/locked"));
    }

    [TestMethod]
    public async Task AnUploadPartWhoseConnectionIsLostBeforeWritingIsWrittenOnANewSession()
    {
        await using var storage = Open();
        var upload = await storage.BeginUploadAsync("a.txt", 6, Token);
        await storage.AppendUploadAsync(upload, 0, Bytes("abc"), Token);
        Server.DropBefore("write");

        await storage.AppendUploadAsync(upload, 3, Bytes("def"), Token);
        await storage.FinishUploadAsync(upload, new RemoteUploadTarget("a.txt", 6, RemoteConflict.Fail), Token);

        Assert.AreEqual("abcdef", Server.Text($"{Home}/a.txt"));
        Assert.HasCount(2, _sftp.Sessions);
    }

    private IRemoteStorage Open() => _provider.Open(FakeSftp.Credentials(), "", Options());

    private static ConnectionOptions Options() => new();

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private async Task<string> TextAsync(RemoteContent content)
    {
        using var bytes = new MemoryStream();
        await content.Stream.CopyToAsync(bytes, Token);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
