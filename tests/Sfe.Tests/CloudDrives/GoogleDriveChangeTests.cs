using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.GoogleDrive;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.CloudDrives;

/// <summary>
/// The changes made at Google and the thumbnails of <see cref="GoogleDriveStorage"/> against
/// <see cref="FakeGoogleDrive"/>: a cursor per corpus (My Drive, each shared drive), changes told in SFE's paths (names
/// of duplicates, folders by id), what is gone or outside the root folder told by id, resets; thumbnails from their
/// short-lived links with the size and length Drive tells. No test calls Google.
/// </summary>
[TestClass]
public sealed class GoogleDriveChangeTests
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
    public async Task TheChangesSinceTheCursorAreToldInPaths()
    {
        var photos = _google.Folder("root", "Photos");
        var docs = _google.Folder("root", "Docs");
        var old = _google.File(photos, "Old.jpg", "old", "image/jpeg");
        var gone = _google.File(docs, "Gone.txt", "gone");
        await using var storage = Open("My Drive");
        var start = await storage.ChangesAsync(null, Token);

        var added = _google.File(photos, "New.jpg", "new", "image/jpeg");
        _google.Rename(docs, "Papers");
        _google.Trash(old);
        _google.Delete(gone);
        var read = await storage.ChangesAsync(start.Cursor, Token);

        Assert.IsEmpty(start.Changes);
        Assert.IsFalse(read.HasMore || read.Reset);
        Assert.HasCount(4, read.Changes);
        var file = read.Changes.Single(c => c.Item is { IsFolder: false });
        Assert.AreEqual(("Photos/New.jpg", added, 3L), (file.Path, file.Item!.Id, file.Item.Size));
        var folder = read.Changes.Single(c => c.Item is { IsFolder: true });
        Assert.AreEqual(("Papers", docs, true), (folder.Path, folder.Item!.Id, folder.Unlisted));
        CollectionAssert.AreEquivalent(
            new[] { old, gone },
            read.Changes.Where(c => c.Item is null).Select(c => c.Id).ToArray()
        );
        Assert.IsTrue(read.Changes.Where(c => c.Item is null).All(c => c.Path.Length == 0));
        Assert.IsEmpty((await storage.ChangesAsync(read.Cursor, Token)).Changes, "Nothing since.");
        Assert.IsTrue(_google.Requests.All(r => GoogleDriveProvider.Rule.Allows(r.Request.RequestUri!)));
    }

    [TestMethod]
    public async Task ItemsSharingANameAreToldByTheNamesTheyAreShownBy()
    {
        var folder = _google.Folder("root", "Team");
        _google.File(folder, "Report.pdf", "one", id: "1aaaaaaFirst");
        await using var storage = Open("My Drive");
        var start = await storage.ChangesAsync(null, Token);

        _google.File(folder, "Report.pdf", "two", id: "1bbbbbbSecond");
        var read = await storage.ChangesAsync(start.Cursor, Token);

        Assert.AreEqual("Team/Report [~1bbbbb].pdf", read.Changes.Single().Path);
        Assert.IsNotNull(await storage.GetAsync(read.Changes.Single().Path, Token), "The path opens the item.");
    }

    [TestMethod]
    public async Task WhatLeavesTheRootFolderOrIsOutsideItIsToldById()
    {
        var photos = _google.Folder("root", "Photos");
        var docs = _google.Folder("root", "Docs");
        var leaving = _google.File(photos, "Leaving.jpg", "x", "image/jpeg");
        await using var storage = Open("My Drive/Photos");
        var start = await storage.ChangesAsync(null, Token);

        _google.MoveTo(leaving, docs);
        var elsewhere = _google.File(docs, "Elsewhere.txt", "y");
        var inside = _google.Folder(photos, "Trips");
        var read = await storage.ChangesAsync(start.Cursor, Token);

        CollectionAssert.AreEqual(
            new[] { $"~{leaving}", $"~{elsewhere}", "Trips" },
            read.Changes.Select(c => c.Item is null ? $"~{c.Id}" : c.Path).ToArray()
        );
    }

    [TestMethod]
    public async Task SharedDrivesAreFollowedEachByItsOwnToken()
    {
        var team = _google.SharedDrive("Team", "0ATeamDrive");
        await using var storage = Open();
        var start = await storage.ChangesAsync(null, Token);

        _google.File(team, "Plan.txt", "plan");
        _google.File("root", "Mine.txt", "mine");
        var read = await storage.ChangesAsync(start.Cursor, Token);

        CollectionAssert.AreEquivalent(
            new[] { "My Drive/Mine.txt", "Shared drives/Team/Plan.txt" },
            read.Changes.Select(c => c.Path).ToArray()
        );
        Assert.IsTrue(
            _google.Requests.Any(r =>
                r.Request.RequestUri!.Query.Contains("driveId=0ATeamDrive", StringComparison.Ordinal)
            )
        );
    }

    [TestMethod]
    public async Task ASharedDriveAddedOrATokenRefusedListsAgain()
    {
        _google.SharedDrive("Team", "0ATeamDrive");
        await using var storage = Open();
        var start = await storage.ChangesAsync(null, Token);
        await using var onlyMine = Open("My Drive");
        var mine = await onlyMine.ChangesAsync(null, Token);

        _google.SharedDrive("Other", "0AOtherDrive");
        var added = await storage.ChangesAsync(start.Cursor, Token);
        _google.ForgottenBefore = _google.ChangeToken + 1;
        var forgotten = await onlyMine.ChangesAsync(mine.Cursor, Token);
        var garbled = await onlyMine.ChangesAsync("not a cursor", Token);

        Assert.IsTrue(added.Reset, "A shared drive more: its items were never listed.");
        Assert.IsTrue(forgotten.Reset);
        Assert.IsTrue(garbled.Reset);
    }

    [TestMethod]
    public async Task ManyChangesComeInPages()
    {
        var folder = _google.Folder("root", "Many");
        await using var storage = Open("My Drive");
        var cursor = (await storage.ChangesAsync(null, Token)).Cursor;
        for (var i = 0; i < 5; i++)
            _google.File(folder, $"{i}.txt", $"{i}");
        _google.PageSize = 2;

        var paths = new List<string>();
        RemoteChanges read;
        var pages = 0;
        do
        {
            read = await storage.ChangesAsync(cursor, Token);
            paths.AddRange(read.Changes.Select(c => c.Path));
            cursor = read.Cursor;
            pages++;
        } while (read.HasMore);

        Assert.AreEqual(3, pages);
        CollectionAssert.AreEqual(
            new[] { "Many/0.txt", "Many/1.txt", "Many/2.txt", "Many/3.txt", "Many/4.txt" },
            paths
        );
    }

    [TestMethod]
    public async Task ThumbnailsComeFromTheirShortLivedLinksWithWhatDriveTellsOfTheFile()
    {
        var photos = _google.Folder("root", "Photos");
        var picture = _google.File(photos, "Turned.jpg", "jpeg", "image/jpeg");
        var video = _google.File(photos, "Clip.mp4", "mp4", "video/mp4");
        _google.File(photos, "Notes.txt", "text");
        _google.Media(picture, 4000, 3000, rotation: 1);
        _google.Media(video, 1920, 1080, durationMillis: 12_500);
        await using var storage = Open("My Drive");

        await using (var one = await storage.ThumbnailAsync("Photos/Turned.jpg", 256, Token))
        {
            Assert.AreEqual("image/png", one!.ContentType);
            Assert.AreEqual($"thumbnail {picture} 256", await new StreamReader(one.Stream).ReadToEndAsync(Token));
        }
        var many = await storage.ThumbnailsAsync(
            ["Photos/Turned.jpg", "Photos/Clip.mp4", "Photos/Notes.txt", "Photos", "Photos/Missing.jpg"],
            640,
            Token
        );

        Assert.AreEqual(new RemoteMedia(3000, 4000, null), many[0]!.Media, "Turned a quarter: as seen.");
        Assert.AreEqual(new RemoteMedia(1920, 1080, 12.5), many[1]!.Media);
        Assert.AreEqual($"thumbnail {video} 640", System.Text.Encoding.UTF8.GetString(many[1]!.Bytes));
        Assert.IsNull(many[2], "Drive has none for it.");
        Assert.IsNull(many[3], "A folder.");
        Assert.IsNull(many[4]);
        var fetched = _google.Requests.Where(r => r.Request.RequestUri!.Host == FakeGoogleDrive.ThumbnailHost).ToList();
        Assert.IsTrue(fetched.All(r => r.Request.Headers.Authorization?.Parameter == _google.AccessToken));
        Assert.IsTrue(_google.Requests.All(r => GoogleDriveProvider.Rule.Allows(r.Request.RequestUri!)));
    }

    [TestMethod]
    public void ThumbnailLinksAreSizedByTheirEnd()
    {
        var link = "https://lh3.googleusercontent.com/drive-storage/AJQWtBN=s220";

        Assert.AreEqual(
            "https://lh3.googleusercontent.com/drive-storage/AJQWtBN=s512",
            DriveThumbnails.Sized(link, 512)?.AbsoluteUri
        );
        Assert.IsNull(DriveThumbnails.Sized("http://lh3.googleusercontent.com/x=s220", 512));
        Assert.IsNull(DriveThumbnails.Sized(null, 512));
    }

    private IRemoteStorage Open(string root = "")
    {
        var options = new ConnectionOptions();
        options.SetAppValue(GoogleDriveProvider.GoogleDriveKind, "clientId", FakeGoogleDrive.ClientId);
        return _provider.Open(FakeGoogleDrive.RefreshToken, root, options);
    }
}
