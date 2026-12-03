using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// The checks of <c>POST api/files/jobs/extract</c> on the entries chosen in an archive's listing (their ids into
/// paths), and of <c>GET api/files/explore</c> on the folder asked for; the extraction itself is in
/// <see cref="ExploreRouteTests"/> and <see cref="ExtractJobTests"/>.
/// </summary>
[TestClass]
public sealed class ExtractRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
        TestArchives.Zip(
            _library.Root,
            "Media/trip.zip",
            ("readme.txt", "hello"),
            ("Day 1/a.txt", "a"),
            ("Day 2/b.txt", "b")
        );
    }

    [TestCleanup]
    public void Cleanup()
    {
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task MoreEntriesThanAllowedAreRefusedBeforeTheArchiveIsRead()
    {
        var many = Enumerable.Range(1, ExploreEndpoints.MaxExtractChosen + 1).Select(id => (long)id).ToList();

        using var response = await PostAsync(new ExtractRequest("Media/none.zip", "ChildDir", Files: many));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Token);
        StringAssert.Contains(body, "\"folders\"");
        StringAssert.Contains(body, $"Choose at most {ExploreEndpoints.MaxExtractChosen} folders and files");
    }

    [TestMethod]
    public async Task UnknownIdsAreNotFound()
    {
        await ListAsync("path=Media/trip.zip");

        using (var folder = await PostAsync(new ExtractRequest("Media/trip.zip", "ChildDir", Folders: [99_999])))
            Assert.AreEqual(HttpStatusCode.NotFound, folder.StatusCode, "a folder id not in the listing");
        using (var file = await PostAsync(new ExtractRequest("Media/trip.zip", "ChildDir", Files: [99_999])))
            Assert.AreEqual(HttpStatusCode.NotFound, file.StatusCode, "a file id not in the listing");
    }

    [TestMethod]
    public async Task AFileChosenInAFolderIsFoundByItsPathAndExtractedByItsName()
    {
        var root = await ListAsync("path=Media/trip.zip");
        var day2 = await ListAsync($"path=Media/trip.zip&folder={root.Items.Single(item => item.Name == "Day 2").Id}");

        var job = await ExtractAsync(
            new ExtractRequest("Media/trip.zip", "ChildDir", NewFolder: false, Files: [day2.Items.Single().Id])
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("b", File.ReadAllText(_library.FullPath("ChildDir/b.txt")));
        Assert.IsFalse(File.Exists(_library.FullPath("ChildDir/readme.txt")));
        Assert.IsFalse(Directory.Exists(_library.FullPath("ChildDir/Day 1")));
    }

    [TestMethod]
    public async Task TheRootChosenExtractsEverythingWhateverTheFilesChosen()
    {
        var root = await ListAsync("path=Media/trip.zip");

        var job = await ExtractAsync(
            new ExtractRequest(
                "Media/trip.zip",
                "ChildDir",
                NewFolder: false,
                Folders: [root.Folder.Id],
                Files: [99_999]
            )
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("hello", File.ReadAllText(_library.FullPath("ChildDir/readme.txt")));
        Assert.AreEqual("a", File.ReadAllText(_library.FullPath("ChildDir/Day 1/a.txt")));
        Assert.AreEqual("b", File.ReadAllText(_library.FullPath("ChildDir/Day 2/b.txt")));
    }

    [TestMethod]
    public async Task EntriesChosenInAFileThatIsNoArchiveAreRefused()
    {
        using var response = await PostAsync(new ExtractRequest("RFile1.txt", "ChildDir", Files: [1]));

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(Token), ExploreEndpoints.NotExplorableType);
    }

    [TestMethod]
    public async Task AFolderIdNotInTheArchiveIsNotListed()
    {
        await ListAsync("path=Media/trip.zip");

        using var response = await _admin.GetAsync($"{V1}/files/explore?path=Media/trip.zip&folder=99999", Token);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    private Task<HttpResponseMessage> PostAsync(ExtractRequest request) =>
        _admin.PostAsJsonAsync($"{V1}/files/jobs/extract", request, Json, Token);

    /// <summary>Starts an extraction and follows it to its end.</summary>
    private async Task<FileJobView> ExtractAsync(ExtractRequest request)
    {
        using var started = await PostAsync(request);
        Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        var view = (await started.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!;
        for (var attempt = 0; attempt < 400 && view.State is FileJobState.Running; attempt++)
        {
            await Task.Delay(25, Token);
            view = (await _admin.GetFromJsonAsync<FileJobView>($"{V1}/files/jobs/{view.Id}", Json, Token))!;
        }
        Assert.AreEqual(FileJobState.Completed, view.State);
        return view;
    }

    /// <summary>A folder's page, once the archive's list is read (202 until then).</summary>
    private async Task<ArchiveListing> ListAsync(string query)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            using var response = await _admin.GetAsync($"{V1}/files/explore?{query}", Token);
            if (response.StatusCode == HttpStatusCode.Accepted)
            {
                await Task.Delay(25, Token);
                continue;
            }
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
            return (await response.Content.ReadFromJsonAsync<ArchiveListing>(Json, Token))!;
        }
        Assert.Fail("The archive's list was never ready.");
        return null!;
    }
}
