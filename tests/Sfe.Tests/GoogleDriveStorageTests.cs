using System.Net;
using System.Text;
using System.Web;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// <see cref="GoogleDriveStorage"/> against <see cref="FakeGoogleDrive"/>: the tree shown (My Drive, shared drives),
/// paths resolved to ids, names of duplicates and of what a path can't hold, pages, reads whole and in part, the
/// space, and Drive's errors as <see cref="RemoteStorageException"/>. No test calls Google.
/// </summary>
[TestClass]
public sealed class GoogleDriveStorageTests
{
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
    public async Task TheTopHoldsMyDriveAndTheSharedDrives()
    {
        _google.SharedDrive("Team", "0ATeamDrive");
        _google.SharedDrive("Team", "0ATeamOther");
        await using var storage = Open();

        var top = await storage.ListAsync("", null, Token);
        var drives = await storage.ListAsync("Shared drives", null, Token);

        Assert.AreEqual("My Drive|Shared drives", Names(top));
        Assert.IsTrue(top.Items.All(i => i.IsFolder));
        Assert.IsFalse(top.Items[0].ReadOnly);
        Assert.IsTrue(top.Items[1].ReadOnly);
        Assert.AreEqual("Team [~0ATeamD]|Team [~0ATeamO]", Names(drives));
        Assert.AreEqual("Shared drives/Team [~0ATeamD]", drives.Items[0].Path);
        Assert.IsNull(await storage.GetAsync("Elsewhere", Token));
    }

    [TestMethod]
    public async Task AFolderIsListedWithWhatDriveTellsOfItsItems()
    {
        var photos = _google.Folder(FakeGoogleDrive.RootId, "Photos");
        _google.File(photos, "Sunrise.jpg", "0123456789", "image/jpeg");
        _google.File(photos, "Notes", mimeType: "application/vnd.google-apps.document");
        _google.File(photos, "Shared.png", "x", "image/png", canEdit: false);
        _google.Folder(photos, "Trips");
        await using var storage = Open();

        var page = await storage.ListAsync("My Drive/Photos", null, Token);

        Assert.AreEqual("Notes|Shared.png|Sunrise.jpg|Trips", Names(page));
        Assert.IsNull(page.Cursor);
        var sunrise = page.Items[2];
        Assert.AreEqual("My Drive/Photos/Sunrise.jpg", sunrise.Path);
        Assert.AreEqual((10L, false, true), (sunrise.Size, sunrise.IsFolder, sunrise.Downloadable));
        Assert.AreEqual(new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc), sunrise.Modified);
        Assert.AreEqual(DateTimeKind.Utc, sunrise.Modified!.Value.Kind);
        Assert.AreEqual("781e5e245d69b566979b86e28d23f2c7", sunrise.Hash);
        Assert.IsNotNull(sunrise.Id);
        Assert.AreEqual((null, false), (page.Items[0].Size, page.Items[0].Downloadable));
        Assert.IsTrue(page.Items[1].ReadOnly);
        Assert.IsTrue(page.Items[3].IsFolder);
        var query = HttpUtility.ParseQueryString(_google.Last("/drive/v3/files").Request.RequestUri!.Query);
        Assert.AreEqual($"'{photos}' in parents and trashed = false", query["q"]);
        Assert.AreEqual(("true", "true"), (query["supportsAllDrives"], query["includeItemsFromAllDrives"]));
    }

    [TestMethod]
    public async Task PathsAreUnderTheConnectionsRootFolder()
    {
        var photos = _google.Folder(FakeGoogleDrive.RootId, "Photos");
        _google.File(_google.Folder(photos, "Trips"), "Beach.jpg", "beach");
        await using var storage = Open("My Drive/Photos");

        var page = await storage.ListAsync("Trips", null, Token);
        var item = await storage.GetAsync("Trips/Beach.jpg", Token);
        var root = await storage.GetAsync("", Token);

        Assert.AreEqual("Trips/Beach.jpg", page.Items.Single().Path);
        Assert.AreEqual(("Beach.jpg", "Trips/Beach.jpg", 5L), (item!.Name, item.Path, item.Size));
        Assert.AreEqual((true, ""), (root!.IsFolder, root.Path));
    }

    [TestMethod]
    public async Task FoldersFoundAreKeptSoADeepPathIsOneQuery()
    {
        var a = _google.Folder(FakeGoogleDrive.RootId, "A");
        var b = _google.Folder(a, "B");
        _google.File(b, "c.txt", "c");
        _google.File(b, "d.txt", "d");
        await using (var first = Open())
            Assert.IsNotNull(await first.GetAsync("My Drive/A/B/c.txt", Token));
        Assert.AreEqual(3, _google.Queries());

        await using var second = Open();
        Assert.IsNotNull(await second.GetAsync("My Drive/A/B/d.txt", Token));
        Assert.AreEqual(4, _google.Queries());
        Assert.AreEqual(1, _google.Queries("d.txt"));
    }

    [TestMethod]
    public async Task ItemsOfOneNameAreShownWithTheStartOfTheirIdAndOpenedByIt()
    {
        _google.File(FakeGoogleDrive.RootId, "Report.pdf", "first", id: "1aaaaaaaaaFirst");
        _google.File(FakeGoogleDrive.RootId, "Report.pdf", "second", id: "1aaaaaaaaaSecond");
        _google.File(FakeGoogleDrive.RootId, "report.pdf", "lower", id: "1bLower");
        await using var storage = Open();

        var page = await storage.ListAsync("My Drive", null, Token);
        var second = await storage.GetAsync("My Drive/Report [~1aaaaaaaaaS].pdf", Token);

        Assert.AreEqual("Report [~1aaaaaaaaaF].pdf|Report [~1aaaaaaaaaS].pdf|report.pdf", Names(page, sorted: true));
        Assert.AreEqual(("1aaaaaaaaaSecond", "My Drive/Report [~1aaaaaaaaaS].pdf"), (second!.Id, second.Path));
        Assert.AreEqual("second", await ReadAsync(storage, "My Drive/Report [~1aaaaaaaaaS].pdf", null));
        Assert.AreEqual("lower", await ReadAsync(storage, "My Drive/report.pdf", null));
        // The plain name is either of them: none.
        Assert.IsNull(await storage.GetAsync("My Drive/Report.pdf", Token));
    }

    [TestMethod]
    public async Task ANameAPathCantHoldIsShownWithLookAlikesAndTheWholeId()
    {
        _google.File(FakeGoogleDrive.RootId, "AC/DC.mp3", "song", id: "1songIdOfDrive");
        _google.File(FakeGoogleDrive.RootId, "..", "dots", id: "1dotsIdOfDrive");
        await using var storage = Open();

        var page = await storage.ListAsync("My Drive", null, Token);

        Assert.AreEqual(".. [~1dotsIdOfDrive]|AC∕DC [~1songIdOfDrive].mp3", Names(page, sorted: true));
        Assert.IsTrue(page.Items.All(i => RemotePaths.Normalize(i.Path) == i.Path));
        Assert.AreEqual("song", await ReadAsync(storage, "My Drive/AC∕DC [~1songIdOfDrive].mp3", null));
        Assert.IsNull(await storage.GetAsync("My Drive/AC∕DC.mp3", Token));
    }

    [TestMethod]
    public async Task AnIdShownOnlyOpensAnItemOfThatFolder()
    {
        var hidden = _google.Folder(FakeGoogleDrive.RootId, "Hidden");
        _google.File(hidden, "a/b", "secret", id: "1secretFileId");
        _google.Folder(FakeGoogleDrive.RootId, "Open");
        await using var storage = Open();

        Assert.IsNotNull(await storage.GetAsync("My Drive/Hidden/a∕b [~1secretFileId]", Token));
        Assert.IsNull(await storage.GetAsync("My Drive/Open/a∕b [~1secretFileId]", Token));
        Assert.IsNull(await storage.GetAsync("My Drive/a∕b [~1secretFileId]", Token));
    }

    [TestMethod]
    public async Task PagesAreCutBetweenNamesSoItemsOfOneNameAreToldApart()
    {
        _google.PageSize = 3;
        foreach (var name in new[] { "a", "b", "c", "c", "d", "e", "f" })
            _google.File(FakeGoogleDrive.RootId, name);
        await using var storage = Open();

        var names = new List<string>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await storage.ListAsync("My Drive", cursor, Token);
            names.AddRange(page.Items.Select(i => i.Name));
            cursor = page.Cursor;
            pages++;
        } while (cursor is not null);

        Assert.HasCount(7, names);
        Assert.AreEqual(2, names.Count(n => n.StartsWith("c [~", StringComparison.Ordinal)));
        Assert.AreEqual(3, pages);
    }

    [TestMethod]
    public async Task AFileIsReadWholeOrInPart()
    {
        _google.File(FakeGoogleDrive.RootId, "a.txt", "0123456789");
        await using var storage = Open();

        await using (var whole = await storage.OpenReadAsync("My Drive/a.txt", null, Token))
        {
            Assert.AreEqual((10L, 10L, null), (whole.Length, whole.TotalLength, whole.Range));
            Assert.AreEqual("0123456789", await new StreamReader(whole.Stream).ReadToEndAsync(Token));
        }
        await using var part = await storage.OpenReadAsync("My Drive/a.txt", new RemoteRange(2, 4), Token);

        Assert.AreEqual(new RemoteRange(2, 4), part.Range);
        Assert.AreEqual((3L, 10L), (part.Length, part.TotalLength));
        Assert.AreEqual("234", await new StreamReader(part.Stream).ReadToEndAsync(Token));
        var download = _google.Last($"/drive/v3/files/{(await storage.GetAsync("My Drive/a.txt", Token))!.Id}");
        Assert.AreEqual("media", HttpUtility.ParseQueryString(download.Request.RequestUri!.Query)["alt"]);
    }

    [TestMethod]
    public async Task WhatHasNoContentOrIsMissingIsNotRead()
    {
        _google.File(FakeGoogleDrive.RootId, "Sheet", mimeType: "application/vnd.google-apps.spreadsheet");
        _google.Folder(FakeGoogleDrive.RootId, "Folder");
        await using var storage = Open();

        var doc = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("My Drive/Sheet", null, Token)
        );
        var folder = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("My Drive/Folder", null, Token)
        );
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.ListAsync("My Drive/Nothing", null, Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, doc.Kind);
        Assert.AreEqual((RemoteErrorKind.NotFound, RemoteErrorKind.NotFound), (folder.Kind, missing.Kind));
        Assert.IsNull(await storage.GetAsync("My Drive/Nothing/x", Token));
    }

    [TestMethod]
    public async Task AFolderOfASharedDriveIsAskedOfThatDrive()
    {
        var team = _google.SharedDrive("Team", "0ATeamDrive");
        _google.File(_google.Folder(team, "Plans"), "plan.txt", "plan");
        await using var storage = Open();

        var page = await storage.ListAsync("Shared drives/Team/Plans", null, Token);

        Assert.AreEqual("Shared drives/Team/Plans/plan.txt", page.Items.Single().Path);
        var query = HttpUtility.ParseQueryString(_google.Last("/drive/v3/files").Request.RequestUri!.Query);
        Assert.AreEqual(("drive", team), (query["corpora"], query["driveId"]));
    }

    [TestMethod]
    public async Task TheSpaceIsTheAccountsQuota()
    {
        await using var storage = Open();

        Assert.AreEqual(new RemoteSpace(1234, 15_000_000_000), await storage.SpaceAsync(Token));
        _google.Limit = null;
        Assert.AreEqual(new RemoteSpace(1234, null), await storage.SpaceAsync(Token));
    }

    [TestMethod]
    public async Task DrivesErrorsComeOutAsKinds()
    {
        await using var storage = Open();
        var about = "/drive/v3/about";

        _google.Failures[about] = () => FakeGoogleDrive.Error(HttpStatusCode.Forbidden, "userRateLimitExceeded");
        Assert.AreEqual(RemoteErrorKind.RateLimited, (await FailureAsync(storage)).Kind);

        _google.Failures[about] = () =>
        {
            var answer = FakeGoogleDrive.Error(HttpStatusCode.TooManyRequests, "rateLimitExceeded");
            answer.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return answer;
        };
        Assert.AreEqual(TimeSpan.FromSeconds(7), (await FailureAsync(storage)).RetryAfter);

        _google.Failures[about] = () => FakeGoogleDrive.Error(HttpStatusCode.Forbidden, "insufficientFilePermissions");
        Assert.AreEqual(RemoteErrorKind.Refused, (await FailureAsync(storage)).Kind);

        _google.Failures[about] = () => FakeGoogleDrive.Error(HttpStatusCode.InternalServerError, "backendError");
        Assert.AreEqual(RemoteErrorKind.Unavailable, (await FailureAsync(storage)).Kind);

        _google.Failures[about] = () =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>proxy</html>") };
        Assert.AreEqual(RemoteErrorKind.Unavailable, (await FailureAsync(storage)).Kind);
    }

    [TestMethod]
    public async Task ChangesAreNotSupportedYet()
    {
        await using var storage = Open();
        using var part = new MemoryStream(Encoding.UTF8.GetBytes("x"));

        Func<Task>[] calls =
        [
            () => storage.CreateFolderAsync("My Drive/New", Token),
            () => storage.DeleteAsync("My Drive/a", Token),
            () => storage.MoveAsync("My Drive/a", "My Drive/b", RemoteConflict.Fail, Token),
            () => storage.CopyAsync("My Drive/a", "My Drive/b", RemoteConflict.Fail, Token),
            () => storage.BeginUploadAsync(Token),
            () => storage.AppendUploadAsync("u", 0, part, Token),
            () => storage.ChangesAsync(null, Token),
            () => storage.ThumbnailAsync("My Drive/a", 256, Token),
        ];
        foreach (var call in calls)
        {
            var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(call);
            Assert.AreEqual(RemoteErrorKind.NotSupported, error.Kind);
        }
        Assert.IsTrue(_google.Requests.All(r => GoogleDriveProvider.Rule.Allows(r.Request.RequestUri!)));
    }

    private IRemoteStorage Open(string root = "")
    {
        var options = new ConnectionOptions();
        options.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientId", FakeGoogleDrive.ClientId);
        return _provider.Open(FakeGoogleDrive.RefreshToken, root, options);
    }

    private async Task<RemoteStorageException> FailureAsync(IRemoteStorage storage) =>
        await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.SpaceAsync(Token));

    private async Task<string> ReadAsync(IRemoteStorage storage, string path, RemoteRange? range)
    {
        await using var content = await storage.OpenReadAsync(path, range, Token);
        return await new StreamReader(content.Stream).ReadToEndAsync(Token);
    }

    private static string Names(RemotePage page, bool sorted = false) =>
        string.Join(
            "|",
            sorted ? page.Items.Select(i => i.Name).Order(StringComparer.Ordinal) : page.Items.Select(i => i.Name)
        );
}
