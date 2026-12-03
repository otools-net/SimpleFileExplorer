using System.Net;
using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Connections.WebDav;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="WebDavStorage"/> against <see cref="FakeWebDav"/>: listings and items from <c>PROPFIND</c>, names
/// escaped and decoded, reads whole and in part, the space, the server's statuses as
/// <see cref="RemoteStorageException"/>, and the root folder below the address. Writes and uploads:
/// <see cref="WebDavWriteTests"/>. No test calls a real server.
/// </summary>
[TestClass]
public sealed class WebDavStorageTests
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
    }

    [TestCleanup]
    public void Cleanup()
    {
        _dav.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task AFolderIsListedWholeWithSizesAndDates()
    {
        _dav.Folder("Photos");
        _dav.Folder("Photos/Trips");
        _dav.File("Photos/Sunrise.jpg", "0123456789", new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc));
        _dav.File("Photos/Trips/deeper.jpg", "x");
        await using var storage = Open();

        var page = await storage.ListAsync("Photos", null, Token);

        Assert.IsNull(page.Cursor);
        var items = page.Items.OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
        Assert.AreEqual("Sunrise.jpg|Trips", string.Join('|', items.Select(i => i.Name)));
        Assert.AreEqual(("Photos/Sunrise.jpg", false, (long?)10), (items[0].Path, items[0].IsFolder, items[0].Size));
        Assert.AreEqual(new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc), items[0].Modified);
        Assert.AreEqual(("Photos/Trips", true, (long?)null), (items[1].Path, items[1].IsFolder, items[1].Size));
        Assert.AreEqual("1", _dav.Sent("PROPFIND").Last().Request.Headers.GetValues("Depth").Single());
    }

    [TestMethod]
    public async Task NamesAreEscapedInAddressesAndShownAsTheyAre()
    {
        _dav.Folder("A b#c");
        _dav.File("A b#c/50% été?.txt", "x");
        await using var storage = Open();

        var page = await storage.ListAsync("A b#c", null, Token);
        var item = await storage.GetAsync("A b#c/50% été?.txt", Token);

        Assert.AreEqual("50% été?.txt", page.Items.Single().Name);
        Assert.AreEqual("A b#c/50% été?.txt", item!.Path);
        StringAssert.EndsWith(
            _dav.Requests[^1].Request.RequestUri!.AbsoluteUri,
            "/A%20b%23c/50%25%20%C3%A9t%C3%A9%3F.txt"
        );
    }

    [TestMethod]
    public async Task AnItemIsReadByItsPathAndWhatIsMissingIsNull()
    {
        _dav.Folder("Photos");
        _dav.File("Photos/a.jpg", "abc");
        await using var storage = Open();

        var top = await storage.GetAsync("", Token);
        var file = await storage.GetAsync("Photos/a.jpg", Token);

        Assert.AreEqual(("", "", true), (top!.Name, top.Path, top.IsFolder));
        Assert.AreEqual(("a.jpg", (long?)3), (file!.Name, file.Size));
        Assert.IsNull(await storage.GetAsync("Photos/none.jpg", Token));
        var listed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("Photos/a.jpg", null, Token)
        );
        Assert.AreEqual(RemoteErrorKind.NotFound, listed.Kind);
    }

    [TestMethod]
    public async Task AFolderAskedWithoutItsSlashIsFollowedToIt()
    {
        _dav.RedirectsFolders = true;
        _dav.Folder("Shared é");
        await using var storage = Open();

        var item = await storage.GetAsync("Shared é", Token);

        Assert.IsTrue(item!.IsFolder);
        Assert.HasCount(2, _dav.Sent("PROPFIND"));
        StringAssert.EndsWith(_dav.Requests[^1].Request.RequestUri!.AbsoluteUri, "/Shared%20%C3%A9/");
    }

    [TestMethod]
    public async Task AFileIsReadWholeOrInPart()
    {
        _dav.File("a.mp4", "0123456789");
        await using var storage = Open();

        await using var whole = await storage.OpenReadAsync("a.mp4", null, Token);
        await using var part = await storage.OpenReadAsync("a.mp4", new RemoteRange(4, 6), Token);
        _dav.ServesRanges = false;
        await using var ignored = await storage.OpenReadAsync("a.mp4", new RemoteRange(4), Token);

        Assert.AreEqual(
            ("0123456789", (long?)10, (RemoteRange?)null),
            (await TextAsync(whole), whole.Length, whole.Range)
        );
        Assert.AreEqual(("456", (long?)10), (await TextAsync(part), part.TotalLength));
        Assert.AreEqual(new RemoteRange(4, 6), part.Range);
        Assert.AreEqual(("0123456789", (RemoteRange?)null), (await TextAsync(ignored), ignored.Range));
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("none.mp4", null, Token)
        );
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
    }

    [TestMethod]
    public async Task TheRootFolderIsBelowTheAddress()
    {
        _dav.Folder("Media");
        _dav.Folder("Media/Films");
        _dav.File("Media/Films/a.mkv", "film");
        await using var storage = Open("Media");

        var top = await storage.ListAsync("", null, Token);
        var films = await storage.ListAsync("Films", null, Token);

        Assert.AreEqual(("Films", "Films"), (top.Items.Single().Name, top.Items.Single().Path));
        Assert.AreEqual("Films/a.mkv", films.Items.Single().Path);
        Assert.AreEqual(
            ("", true),
            ((await storage.GetAsync("", Token))!.Path, (await storage.GetAsync("", Token))!.IsFolder)
        );
    }

    [TestMethod]
    public async Task TheSpaceIsTheQuotaTheServerTells()
    {
        await using var storage = Open();

        var none = await storage.SpaceAsync(Token);
        _dav.Quota = (300, 700);
        var told = await storage.SpaceAsync(Token);
        _dav.Quota = (300, -3);
        var unlimited = await storage.SpaceAsync(Token);

        Assert.IsNull(none);
        Assert.AreEqual(new RemoteSpace(300, 1000), told);
        Assert.AreEqual(new RemoteSpace(300, null), unlimited);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.Unauthorized, RemoteErrorKind.CredentialsEnded)]
    [DataRow(HttpStatusCode.Forbidden, RemoteErrorKind.Refused)]
    [DataRow(HttpStatusCode.Locked, RemoteErrorKind.Refused)]
    [DataRow(HttpStatusCode.InsufficientStorage, RemoteErrorKind.TooLarge)]
    [DataRow(HttpStatusCode.TooManyRequests, RemoteErrorKind.RateLimited)]
    [DataRow(HttpStatusCode.BadGateway, RemoteErrorKind.Unavailable)]
    [DataRow(HttpStatusCode.Found, RemoteErrorKind.Unavailable)]
    public async Task TheServersStatusesAreRemoteErrors(HttpStatusCode status, RemoteErrorKind kind)
    {
        _dav.Failures["Photos"] = () =>
        {
            var answer = new HttpResponseMessage(status);
            answer.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return answer;
        };
        await using var storage = Open();

        var failed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("Photos", null, Token)
        );

        Assert.AreEqual(kind, failed.Kind);
        Assert.AreEqual(kind == RemoteErrorKind.RateLimited ? TimeSpan.FromSeconds(7) : null, failed.RetryAfter);
        Assert.DoesNotContain("nas.example", failed.Message);
    }

    [TestMethod]
    public async Task AnAnswerOfAnotherShapeIsUnavailable()
    {
        _dav.Failures["Photos"] = () =>
            new HttpResponseMessage(HttpStatusCode.MultiStatus) { Content = new StringContent("<html><body>") };
        await using var storage = Open();

        var failed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("Photos", null, Token)
        );

        Assert.AreEqual(RemoteErrorKind.Unavailable, failed.Kind);
    }

    [TestMethod]
    public async Task ThumbnailsAndChangesAreNotSupported()
    {
        _dav.File("a.jpg", "x");
        await using var storage = Open();

        var thumbnail = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ThumbnailAsync("a.jpg", 256, Token)
        );
        var changes = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.ChangesAsync(null, Token));

        Assert.AreEqual((RemoteErrorKind.NotSupported, RemoteErrorKind.NotSupported), (thumbnail.Kind, changes.Kind));
    }

    private IRemoteStorage Open(string root = "") =>
        _provider.Open(FakeWebDav.Credentials(), root, new ConnectionOptions());

    private static async Task<string> TextAsync(RemoteContent content)
    {
        using var reader = new StreamReader(content.Stream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }
}
