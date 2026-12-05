using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>Scans, searches, folders removed from the index, duplicates and missing files, through HTTP.</summary>
[TestClass]
public sealed class IndexRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        // Signed in as the server administrator the setup creates: every right.
        _client = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task SearchPagesFollowTheCursor()
    {
        using var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);
        await WaitForScanAsync();

        var first = await GetAsync<SearchResults>($"{V1}/search?q=File&limit=3");
        var second = await GetAsync<SearchResults>(
            $"{V1}/search?q=File&limit=3&after={Uri.EscapeDataString(first.Next!)}"
        );

        Assert.IsTrue(first.HasMore);
        Assert.IsEmpty(first.Items.Select(i => i.Path).Intersect(second.Items.Select(i => i.Path)));
    }

    [TestMethod]
    public async Task SearchSortsByTheRequestedField()
    {
        using var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);
        await WaitForScanAsync();

        var first = await GetAsync<SearchResults>($"{V1}/search?q=&limit=3&sort=size&desc=true");
        var second = await GetAsync<SearchResults>(
            $"{V1}/search?q=&limit=3&sort=size&desc=true&after={Uri.EscapeDataString(first.Next!)}"
        );

        var sizes = first.Items.Concat(second.Items).Select(i => i.Size!.Value).ToArray();
        CollectionAssert.AreEqual(sizes.OrderDescending().ToArray(), sizes);
    }

    [TestMethod]
    public async Task ScanThenSearch()
    {
        using var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token);
        Assert.AreEqual(HttpStatusCode.Accepted, start.StatusCode);

        var status = await WaitForScanAsync();
        Assert.AreEqual(ScanState.Completed, status.State);
        Assert.AreEqual(_library.DirectoryCount, status.DirectoriesScanned);
        Assert.AreEqual(0, status.Errors);
        Assert.AreEqual(0, status.DirectoriesQueued);

        var results = await GetAsync<SearchResults>($"{V1}/search?q=" + Uri.EscapeDataString("episode e:mkv"));
        CollectionAssert.AreEquivalent(
            new[] { "Media/Episode 2.mkv", "Media/Episode 10.mkv" },
            results.Items.Select(i => i.Path).ToArray()
        );
        Assert.IsFalse(results.HasMore);
    }

    [TestMethod]
    public async Task ScannedImagesAreListedAndFoundWithTheirResolution()
    {
        // A PNG's signature and header chunk: 1280×720.
        byte[] png =
        [
            0x89,
            0x50,
            0x4E,
            0x47,
            0x0D,
            0x0A,
            0x1A,
            0x0A,
            0,
            0,
            0,
            13,
            (byte)'I',
            (byte)'H',
            (byte)'D',
            (byte)'R',
            0,
            0,
            5,
            0,
            0,
            0,
            2,
            0xD0,
            8,
            2,
            0,
            0,
            0,
        ];
        await File.WriteAllBytesAsync(_library.FullPath("Media/screen.png"), png, Token);
        using (var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
        {
            Assert.AreEqual(HttpStatusCode.Accepted, start.StatusCode);
        }

        Assert.AreEqual(ScanState.Completed, (await WaitForScanAsync()).State);

        var listed = (await GetAsync<DirectoryListing>($"{V1}/browse?path=Media")).Items.Single(i =>
            i.Name == "screen.png"
        );
        var found = (
            await GetAsync<SearchResults>($"{V1}/search?q=" + Uri.EscapeDataString("r:>=1280x720"))
        ).Items.Single();

        Assert.AreEqual((1280, 720), (listed.Width, listed.Height));
        Assert.AreEqual(("Media/screen.png", 1280, 720), (found.Path, found.Width, found.Height));
        Assert.IsEmpty((await GetAsync<SearchResults>($"{V1}/search?q=" + Uri.EscapeDataString("w:>1280"))).Items);
    }

    [TestMethod]
    public async Task ScanRejectsPathsOutsideTheLibrary()
    {
        using var response = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest("../.."), Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task FileTrackingRoutesListDuplicatesAndRelinkMissingFiles()
    {
        File.Copy(_library.FullPath("Media/photo.jpg"), _library.FullPath("photo copy.jpg"));
        using var created = await _client.PostAsJsonAsync($"{V1}/tags", new TagInput("Kept"), Json, Token);
        var tag = (await created.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!;
        using (var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
        {
            await WaitForScanAsync();
        }

        using (
            await _client.PostAsJsonAsync(
                $"{V1}/file-tags",
                new FileTagChange(["Media/Episode 2.mkv"], Add: [tag.Id]),
                Json,
                Token
            )
        ) { }

        var duplicates = await GetAsync<DuplicateResults>($"{V1}/duplicates");
        var group = Assert.ContainsSingle(duplicates.Groups);
        CollectionAssert.AreEquivalent(
            new[] { "Media/photo.jpg", "photo copy.jpg" },
            group.Files.Select(f => f.Path).ToArray()
        );
        using (var invalid = await _client.GetAsync($"{V1}/duplicates?path=../..", Token))
            Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);

        Assert.IsTrue(duplicates.CanRemove);
        using (
            var same = await _client.PostAsJsonAsync(
                $"{V1}/duplicates/remove",
                new RemoveDuplicateRequest("photo copy.jpg", "photo copy.jpg"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, same.StatusCode);
        }

        using (
            var removed = await _client.PostAsJsonAsync(
                $"{V1}/duplicates/remove",
                new RemoveDuplicateRequest("photo copy.jpg", "Media/photo.jpg"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, removed.StatusCode);
            var body = (await removed.Content.ReadFromJsonAsync<RemovedDuplicate>(Json, Token))!;
            Assert.AreEqual("Media/photo.jpg", body.Kept.Path);
            Assert.IsNotNull(body.TrashId, "Moved to the trash");
        }
        Assert.IsFalse(File.Exists(_library.FullPath("photo copy.jpg")));

        // Deleted: kept as missing, then relinked by hand to another file.
        File.Delete(_library.FullPath("Media/Episode 2.mkv"));
        using (var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
        {
            Assert.AreEqual(1, (await WaitForScanAsync()).Missing);
        }

        var missing = await GetAsync<MissingFileResults>($"{V1}/missing-files");
        var item = Assert.ContainsSingle(missing.Items);
        Assert.AreEqual(1, missing.Total);

        using (
            var bad = await _client.PostAsJsonAsync(
                $"{V1}/missing-files/{item.Id}/relink",
                new RelinkRequest("Nope.mkv"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, bad.StatusCode);
        }

        using (
            var relinked = await _client.PostAsJsonAsync(
                $"{V1}/missing-files/{item.Id}/relink",
                new RelinkRequest("Media/Episode 10.mkv"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.NoContent, relinked.StatusCode);
        }

        var tags = await GetAsync<FileTags>($"{V1}/file-tags?path=Media/Episode%2010.mkv");
        Assert.AreEqual(tag.Id, Assert.ContainsSingle(tags.Tags).Id);
        using (var gone = await _client.DeleteAsync($"{V1}/missing-files/{item.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, gone.StatusCode);
        using var pass = await _client.PostAsync($"{V1}/missing-files/relink", null, Token);
        Assert.AreEqual(0, (await pass.Content.ReadFromJsonAsync<RelinkPassResult>(Json, Token))!.Remaining);
    }

    [TestMethod]
    public async Task RemovedFolderCanBeExcludedFromScans()
    {
        using (var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
        {
            await WaitForScanAsync();
        }

        var folder = await GetAsync<IndexedFolder>($"{V1}/index/folder?path=Media");
        Assert.IsTrue(folder.Indexed);
        Assert.IsFalse(folder.Excluded);
        Assert.IsGreaterThan(0, folder.Files);

        using var removed = await _client.DeleteAsync($"{V1}/index/folder?path=Media&exclude=true", Token);
        var result = (await removed.Content.ReadFromJsonAsync<RemovedFromIndex>(Json, Token))!;
        Assert.AreEqual(folder.Files, result.Files);
        Assert.IsTrue(result.Excluded);
        // A setting of the library: its folders mean nothing to the server or another library.
        CollectionAssert.Contains(
            (await GetAsync<SettingsView>($"{V1}/settings?level=tenant")).Values.Scan.ExcludedFolders,
            "Media"
        );
        CollectionAssert.DoesNotContain(
            (await GetAsync<SettingsView>($"{V1}/settings?level=server")).Values.Scan.ExcludedFolders,
            "Media"
        );

        // A scan of the whole library leaves it out.
        using (var start = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Token))
        {
            await WaitForScanAsync();
        }

        var after = await GetAsync<IndexedFolder>($"{V1}/index/folder?path=Media");
        Assert.IsFalse(after.Indexed);
        Assert.AreEqual(0, after.Files);
        Assert.IsTrue(after.Excluded);

        using var outside = await _client.DeleteAsync($"{V1}/index/folder?path=../..", Token);
        Assert.AreEqual(HttpStatusCode.BadRequest, outside.StatusCode);
    }

    /// <summary>The scan's status once it stopped running; a busy machine gets <see cref="SlowWork.Limit"/>.</summary>
    private async Task<ScanStatus> WaitForScanAsync()
    {
        var deadline = DateTime.UtcNow + SlowWork.Limit(60);
        while (true)
        {
            var status = await GetAsync<ScanStatus>($"{V1}/scan");
            if (status.State != ScanState.Running)
                return status;
            Assert.IsLessThan(deadline, DateTime.UtcNow, "Scan did not finish in time.");
            await Task.Delay(50, Token);
        }
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
