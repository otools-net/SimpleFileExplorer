using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.FileProtocols;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;
using static Otools.Net.Sfe.Tests.Infrastructure.Connections.LiveWebDavServer;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// What <c>NextcloudProvider</c> adds to WebDAV, against a real Nextcloud: inconclusive unless
/// <c>SFE_TEST_WEBDAV_ADDRESS</c> names one and <c>SFE_TEST_WEBDAV_KIND</c> is <c>nextcloud</c>
/// (<see cref="LiveWebDavServer"/>; <c>agents/tools/nextcloud-check/run.sh</c> starts one in Docker and runs these
/// with <see cref="WebDavLiveTests"/>). The read-only test needs a second account sharing a folder
/// (<c>SFE_TEST_NEXTCLOUD_SHARER</c>, password <c>SFE_TEST_NEXTCLOUD_SHARER_PASSWORD</c>). Each test works in a folder
/// of its own, removed after (into the trash); files of a few bytes.
/// </summary>
[TestClass]
[TestCategory("LiveWebDav")]
[DoNotParallelize] // One test at a time: a Nextcloud on SQLite (the check's) answers "database is locked" otherwise.
public sealed class NextcloudLiveTests
{
    private static readonly string? Sharer = Environment.GetEnvironmentVariable("SFE_TEST_NEXTCLOUD_SHARER");
    private static readonly string SharerPassword = Environment.GetEnvironmentVariable(
        "SFE_TEST_NEXTCLOUD_SHARER_PASSWORD"
    ) ?? "";

    private string _spools = null!;
    private IConnectionProvider _provider = null!;
    private string _folder = null!;
    private ConnectionGrant _grant = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Address) || !IsNextcloud)
            Assert.Inconclusive("Run agents/tools/nextcloud-check/run.sh (a Nextcloud in Docker) for these.");
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = Provider(_spools);
        _grant = (await _provider.BeginSignInAsync(Start(Password), Token)).Grant!;
        _folder = $"sfe-live-{Guid.NewGuid():N}";
        await using var top = _provider.Open(_grant.Credentials, "", new ConnectionOptions());
        await top.CreateFolderAsync(_folder, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (string.IsNullOrEmpty(Address) || !IsNextcloud)
            return;
        await using (var top = _provider.Open(_grant.Credentials, "", new ConnectionOptions()))
            await top.DeleteAsync(_folder, CancellationToken.None);
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task TheAccountIsFoundFromAnyAddressOfTheServer()
    {
        var files = new Uri(new Uri(Address!), $"apps/files/?dir=/{_folder}").AbsoluteUri;
        var start = Start(Password) with
        {
            Fields = new Dictionary<string, string>(Start(Password).Fields) { ["address"] = files },
        };

        var grant = (await _provider.BeginSignInAsync(start, Token)).Grant!;

        Assert.AreEqual(_grant.AccountId, grant.AccountId);
        Assert.StartsWith($"{Name}@https://", grant.AccountId);
        TestContext.WriteLine($"Account: {grant.Account} ({grant.AccountId})");
    }

    [TestMethod]
    public async Task IdsStayAcrossMovesAndDeletesGoToTheTrash()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Trips", Token);
        var file = await UploadAsync(storage, "Trips/sea.txt", "sea", new DateTimeOffset(2024, 5, 6, 7, 8, 9, default));

        var moved = await storage.MoveAsync("Trips", "Journeys", RemoteConflict.Fail, Token);
        var inside = (await storage.GetAsync("Journeys/sea.txt", Token))!;
        var copy = await storage.CopyAsync("Journeys/sea.txt", "copy.txt", RemoteConflict.Fail, Token);
        await storage.DeleteAsync("copy.txt", Token);

        Assert.IsNotNull(file.Id);
        Assert.AreEqual(file.Id, inside.Id);
        Assert.IsNotNull(moved.Id);
        Assert.AreNotEqual(file.Id, copy.Id);
        Assert.AreEqual(new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc), inside.Modified);
        Assert.Contains("copy.txt", await TrashedAsync());
        Assert.IsFalse(inside.ReadOnly);
    }

    [TestMethod]
    public async Task APictureHasAPreviewAndOtherFilesNone()
    {
        await using var storage = Open();
        var png = await File.ReadAllBytesAsync(TestSamples.PathOf("testsrc-64x48-still.png"), Token);
        await UploadAsync(storage, "still.png", png);
        // Nextcloud previews text files too: random bytes have none.
        await UploadAsync(storage, "data.bin", [0, 159, 146, 150, 7]);

        await using var preview = await storage.ThumbnailAsync("still.png", 64, Token);
        var none = await storage.ThumbnailAsync("data.bin", 64, Token);
        var space = await storage.SpaceAsync(Token);

        Assert.IsNotNull(preview);
        Assert.StartsWith("image/", preview.ContentType);
        Assert.IsGreaterThan(0L, preview.Length ?? 0);
        Assert.IsNull(none);
        Assert.IsTrue(space is { Used: > 0 });
        TestContext.WriteLine($"Preview {preview.ContentType}, {preview.Length} bytes; space {space}");
    }

    [TestMethod]
    public async Task AFolderSharedForViewingOnlyIsReadOnly()
    {
        if (string.IsNullOrEmpty(Sharer))
            Assert.Inconclusive("Set SFE_TEST_NEXTCLOUD_SHARER (agents/tools/nextcloud-check/run.sh makes one).");
        var shared = $"sfe-shared-{Guid.NewGuid():N}";
        using var http = new HttpClient(Transport());
        await SendAsSharerAsync(http, new HttpMethod("MKCOL"), $"remote.php/dav/files/{Sharer}/{shared}/");
        try
        {
            await SendAsSharerAsync(
                http,
                HttpMethod.Post,
                "ocs/v2.php/apps/files_sharing/api/v1/shares?format=json",
                $"path=/{shared}&shareType=0&shareWith={Uri.EscapeDataString(Name)}&permissions=1"
            );
            await using var top = _provider.Open(_grant.Credentials, "", new ConnectionOptions());

            var item = await top.GetAsync(shared, Token);

            Assert.IsNotNull(item, "The share is in the account's top folder (accepted by itself).");
            Assert.IsTrue(item.ReadOnly);
            Assert.IsFalse((await top.GetAsync(_folder, Token))!.ReadOnly);
        }
        finally
        {
            await SendAsSharerAsync(http, HttpMethod.Delete, $"remote.php/dav/files/{Sharer}/{shared}/");
        }
    }

    private IRemoteStorage Open() => _provider.Open(_grant.Credentials, _folder, new ConnectionOptions());

    /// <summary>The names in the account's trash (Nextcloud's own WebDAV folder of it).</summary>
    private async Task<string> TrashedAsync()
    {
        using var http = new HttpClient(Transport());
        var account = _grant.AccountId!;
        var id = account[..account.IndexOf('@', StringComparison.Ordinal)];
        using var request = new HttpRequestMessage(
            new HttpMethod("PROPFIND"),
            new Uri(new Uri(Address!), $"remote.php/dav/trashbin/{Uri.EscapeDataString(id)}/trash/")
        );
        request.Headers.Authorization = Basic(Name, Password);
        request.Headers.Add("Depth", "1");
        using var response = await http.SendAsync(request, Token);
        Assert.AreEqual(HttpStatusCode.MultiStatus, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Token);
    }

    private async Task SendAsSharerAsync(HttpClient http, HttpMethod method, string path, string? form = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(new Uri(Address!), path));
        request.Headers.Authorization = Basic(Sharer!, SharerPassword);
        request.Headers.Add("OCS-APIRequest", "true");
        if (form is not null)
            request.Content = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded");
        using var response = await http.SendAsync(request, Token);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{method} {path}: {(int)response.StatusCode}");
    }

    private Task<RemoteItem> UploadAsync(IRemoteStorage storage, string path, string text, DateTimeOffset modified) =>
        UploadAsync(storage, path, Encoding.UTF8.GetBytes(text), modified);

    private async Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        byte[] bytes,
        DateTimeOffset? modified = null
    )
    {
        var upload = await storage.BeginUploadAsync(path, bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes), Token);
        var target = new RemoteUploadTarget(path, bytes.Length, RemoteConflict.Fail, modified);
        await storage.FinishUploadAsync(upload, target, Token);
        return (await storage.GetAsync(path, Token))!;
    }

    private static AuthenticationHeaderValue Basic(string name, string password) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{name}:{password}")));
}
