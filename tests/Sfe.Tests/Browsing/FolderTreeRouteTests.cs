using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// The folder tree's route (<c>GET api/browse/folders</c>): sub-folders only, by pages, and their arrows.
/// </summary>
[TestClass]
public sealed class FolderTreeRouteTests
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
    public async Task TheRootListsItsFoldersOnlyAndWhichHoldFolders()
    {
        Directory.CreateDirectory(_library.FullPath(".sfe/trash"));

        var root = await GetAsync<SubFolderPage>($"{V1}/browse/folders");

        Assert.AreEqual("", root.Path);
        CollectionAssert.AreEqual(
            new[] { "ChildDir", "Media", "RepeatedDir", "SpecialDir" },
            root.Items.Select(i => i.Name).ToArray(),
            "No file, and never SFE's work folder"
        );
        CollectionAssert.AreEqual(
            new bool?[] { false, false, true, true },
            root.Items.Select(i => i.HasChildren).ToArray()
        );
        Assert.AreEqual(
            "RepeatedDir/ChildDir",
            (await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=RepeatedDir")).Items[0].Path
        );
        Assert.AreEqual(4, root.Total);
        Assert.IsNull(root.Next);
    }

    [TestMethod]
    public async Task PagesFollowEachOtherInNaturalOrder()
    {
        for (var number = 1; number <= 25; number++)
            Directory.CreateDirectory(_library.FullPath($"Many/Folder {number}"));

        var first = await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=Many&limit=10");
        var second = await GetAsync<SubFolderPage>(
            $"{V1}/browse/folders?path=Many&limit=10&after={Uri.EscapeDataString(first.Next!)}"
        );
        var last = await GetAsync<SubFolderPage>(
            $"{V1}/browse/folders?path=Many&limit=10&after={Uri.EscapeDataString(second.Next!)}"
        );

        Assert.AreEqual(25, first.Total);
        Assert.AreEqual("Folder 10", first.Next);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 25).Select(n => $"Folder {n}").ToArray(),
            first.Items.Concat(second.Items).Concat(last.Items).Select(i => i.Name).ToArray()
        );
        Assert.IsNull(last.Next);
    }

    [TestMethod]
    public async Task AFolderAddedOnDiskShowsAtOnce()
    {
        await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=ChildDir");
        Directory.CreateDirectory(_library.FullPath("ChildDir/New"));

        var after = await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=ChildDir");
        var root = await GetAsync<SubFolderPage>($"{V1}/browse/folders");

        CollectionAssert.AreEqual(new[] { "New" }, after.Items.Select(i => i.Name).ToArray());
        Assert.IsTrue(root.Items.Single(i => i.Name == "ChildDir").HasChildren);
    }

    [TestMethod]
    public async Task AFolderOfManyFilesIsAskedOfTheIndex()
    {
        for (var number = 0; number < LibraryBrowser.PeekEntries + 10; number++)
        {
            _library.AddFile($"Big/Files/a{number:000}.txt", 1);
            _library.AddFile($"Big/Folder/a{number:000}.txt", 1);
        }
        Directory.CreateDirectory(_library.FullPath("Big/Folder/zz"));

        var unscanned = await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=Big");
        await ScanAsync();
        var scanned = await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=Big");

        // Name order on NTFS: the first entries are files, so only the index can tell.
        Assert.IsNull(unscanned.Items.Single(i => i.Name == "Files").HasChildren, "Too many files to tell");
        Assert.IsFalse(scanned.Items.Single(i => i.Name == "Files").HasChildren);
        Assert.IsTrue(scanned.Items.Single(i => i.Name == "Folder").HasChildren);
    }

    [TestMethod]
    public async Task HiddenFoldersFollowTheSetting()
    {
        var hidden = Directory.CreateDirectory(_library.FullPath("ChildDir/.Hidden"));
        hidden.Attributes |= FileAttributes.Hidden;

        var page = await GetAsync<SubFolderPage>($"{V1}/browse/folders?path=ChildDir");
        var root = await GetAsync<SubFolderPage>($"{V1}/browse/folders");

        Assert.IsEmpty(page.Items);
        Assert.IsFalse(root.Items.Single(i => i.Name == "ChildDir").HasChildren);
    }

    [TestMethod]
    [DataRow($"{V1}/browse/folders?path=..")]
    [DataRow($"{V1}/browse/folders?path=Missing")]
    [DataRow($"{V1}/browse/folders?path=.sfe")]
    [DataRow($"{V1}/browse/folders?path=RFile1.txt")]
    public async Task PathsOutsideOrMissingAreNotFound(string url)
    {
        Directory.CreateDirectory(_library.FullPath(".sfe"));
        using var response = await _client.GetAsync(url, Token);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task ScanAsync()
    {
        using (var started = await _client.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Json, Token))
            Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode);
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((await GetAsync<ScanStatus>($"{V1}/scan")).State != ScanState.Running)
                return;
            await Task.Delay(50, Token);
        }
        Assert.Fail("The scan didn't end.");
    }

    private async Task<T> GetAsync<T>(string url)
    {
        using var response = await _client.GetAsync(url, Token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
