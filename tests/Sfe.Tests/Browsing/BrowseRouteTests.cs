using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Settings.Models;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>Folder listings, siblings and covers, and paths refused or missing, through HTTP.</summary>
[TestClass]
public sealed class BrowseRouteTests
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
    public async Task BrowseListsFoldersFirstInNaturalOrder()
    {
        var root = await GetAsync<DirectoryListing>($"{V1}/browse");

        Assert.AreEqual("", root.Path);
        Assert.IsNull(root.ParentPath);
        Assert.AreEqual(4, root.DirectoryCount);
        CollectionAssert.AreEqual(
            new[] { "ChildDir", "Media", "RepeatedDir", "SpecialDir", "100%_done[1].txt", "RFile1.txt", "RFile2" },
            root.Items.Select(i => i.Name).ToArray()
        );

        var media = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media");
        CollectionAssert.AreEqual(
            new[] { "Episode 2.mkv", "Episode 10.mkv", "Holiday 2020.mp4", "photo.jpg" },
            media.Items.Select(i => i.Name).ToArray()
        );
        Assert.AreEqual(ItemKind.Video, media.Items[0].Kind);
        Assert.AreEqual(ItemKind.Image, media.Items[3].Kind);
        Assert.AreEqual("", media.ParentPath);
        CollectionAssert.AreEqual(new[] { "Root", "Media" }, media.Breadcrumbs.Select(b => b.Name).ToArray());
    }

    [TestMethod]
    public async Task BrowseSortsAndPages()
    {
        var bySize = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media&sort=size&desc=true&offset=1&limit=2");

        Assert.AreEqual(4, bySize.Total);
        CollectionAssert.AreEqual(
            new[] { "Episode 10.mkv", "Episode 2.mkv" },
            bySize.Items.Select(i => i.Name).ToArray()
        );
    }

    [TestMethod]
    public async Task SiblingsFollowTheParentsOrder()
    {
        var media = await GetAsync<FolderSiblings>($"{V1}/browse/siblings?path=Media");
        var first = await GetAsync<FolderSiblings>($"{V1}/browse/siblings?path=ChildDir");
        var reversed = await GetAsync<FolderSiblings>($"{V1}/browse/siblings?path=Media&sort=name&desc=true");
        var root = await GetAsync<FolderSiblings>($"{V1}/browse/siblings");

        Assert.AreEqual("ChildDir", media.Previous?.Path);
        Assert.AreEqual("RepeatedDir", media.Next?.Path);
        Assert.AreEqual(2, media.Position);
        Assert.AreEqual(4, media.Count);
        Assert.IsNull(first.Previous);
        Assert.AreEqual("Media", first.Next?.Path);
        Assert.AreEqual("RepeatedDir", reversed.Previous?.Path);
        Assert.AreEqual("ChildDir", reversed.Next?.Path);
        Assert.IsNull(root.Previous);
        Assert.IsNull(root.Next);
        Assert.AreEqual(0, root.Position);
    }

    [TestMethod]
    public async Task FolderCoversShowTheFirstPictures()
    {
        foreach (var name in new[] { "p10.jpg", "p2.png", "p1.jpg", "p3.webp", "p20.gif", "notes.txt", "song.mp3" })
            _library.AddFile($"Pictures/{name}", 10);
        _library.AddFile("Pictures/Inner/p0.jpg", 10);
        var thumbnails = (await GetAsync<ClientConfig>($"{V1}/config")).Features.Thumbnails;

        var covers = await PostCoversAsync("Pictures", "Media", "ChildDir", "..", "Missing");

        CollectionAssert.AreEqual(new[] { "Pictures", "Media", "ChildDir" }, covers.Select(c => c.Path).ToArray());
        CollectionAssert.AreEqual(
            new[] { "p1.jpg", "p2.png", "p3.webp", "p10.jpg" },
            covers[0].Items.Select(i => i.Name).ToArray()
        );
        // Videos only count when they have a thumbnail to show.
        CollectionAssert.AreEqual(
            thumbnails
                ? new[] { "Episode 2.mkv", "Episode 10.mkv", "Holiday 2020.mp4", "photo.jpg" }
                : new[] { "photo.jpg" },
            covers[1].Items.Select(i => i.Name).ToArray()
        );
        Assert.IsEmpty(covers[2].Items);

        // A file added to the folder changes its cover.
        _library.AddFile("Pictures/a.jpg", 10);
        var updated = await PostCoversAsync("Pictures");
        CollectionAssert.AreEqual(
            new[] { "a.jpg", "p1.jpg", "p2.png", "p3.webp" },
            updated[0].Items.Select(i => i.Name).ToArray()
        );

        // The number of pictures is a setting; 0 turns them off.
        Assert.AreEqual(4, (await GetAsync<ClientConfig>($"{V1}/config")).FolderPictures);
        var settings = await GetAsync<SettingsView>($"{V1}/settings");
        settings.Values.Browse.FolderPictures = 2;
        (await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token)).Dispose();
        var two = await PostCoversAsync("Pictures");
        settings.Values.Browse.FolderPictures = 0;
        (await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token)).Dispose();
        var off = await PostCoversAsync("Pictures");
        settings.Values.Browse.FolderPictures = LibraryBrowser.MaxFolderPictures + 1;
        using var invalid = await _client.PutAsJsonAsync($"{V1}/settings", settings.Values, Json, Token);

        CollectionAssert.AreEqual(new[] { "a.jpg", "p1.jpg" }, two[0].Items.Select(i => i.Name).ToArray());
        Assert.IsEmpty(off[0].Items);
        Assert.AreEqual(0, (await GetAsync<ClientConfig>($"{V1}/config")).FolderPictures);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        StringAssert.Contains(await invalid.Content.ReadAsStringAsync(Token), "browse.folderPictures");

        using var tooMany = await _client.PostAsJsonAsync(
            $"{V1}/browse/covers",
            new FolderCoversRequest(Enumerable.Repeat("Media", LibraryBrowser.MaxCoverPaths + 1).ToList()),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    private async Task<List<FolderCover>> PostCoversAsync(params string[] paths)
    {
        using var response = await _client.PostAsJsonAsync(
            $"{V1}/browse/covers",
            new FolderCoversRequest(paths),
            Json,
            Token
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<FolderCover>>(Json, Token))!;
    }

    [TestMethod]
    [DataRow($"{V1}/browse/siblings?path=..")]
    [DataRow($"{V1}/browse/siblings?path=Missing")]
    [DataRow($"{V1}/browse?path=..")]
    [DataRow($"{V1}/browse?path=C:/Windows")]
    [DataRow($"{V1}/browse?path=Missing")]
    [DataRow($"{V1}/files/raw/..%2F..%2Fwin.ini")]
    [DataRow($"{V1}/files/raw/Missing.txt")]
    [DataRow($"{V1}/files/animated/Missing.gif")]
    [DataRow($"{V1}/files/animated/..%2F..%2Fwin.ini")]
    [DataRow($"{V1}/thumbnails/RFile1.txt")]
    [DataRow($"{V1}/pictures/RFile1.txt")]
    [DataRow($"{V1}/pictures/Missing.heic")]
    [DataRow($"{V1}/pictures/..%2F..%2Fwin.ini")]
    [DataRow($"{V1}/trickplay/files/Media/Holiday%202020.mp4")]
    [DataRow($"{V1}/trickplay/files/Media/Holiday%202020.mp4?sheet=0")]
    [DataRow($"{V1}/unknown")]
    public async Task InvalidOrMissingPathsReturnNotFound(string url)
    {
        using var response = await _client.GetAsync(url, Token);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task NextBrowsePagesSeeFolderChanges()
    {
        var first = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media&limit=2");
        var second = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media&offset=2&limit=10");
        Assert.AreEqual(first.Total, second.Total);
        Assert.IsEmpty(first.Items.Select(i => i.Path).Intersect(second.Items.Select(i => i.Path)));

        // Adding a file changes the folder: the cached listing of the first page is not reused.
        _library.AddFile("Media/zz new.txt", 1);
        var third = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media&offset=2&limit=10");
        Assert.AreEqual(first.Total + 1, third.Total);
        Assert.AreEqual("Media/zz new.txt", third.Items[^1].Path);
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
