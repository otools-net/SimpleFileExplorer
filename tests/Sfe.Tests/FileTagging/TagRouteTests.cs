using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.FileTagging;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>Tags and the tags of files: creating, editing, tagging, searching, problems, through HTTP.</summary>
[TestClass]
public sealed class TagRouteTests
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
    public async Task CreateTagThenTagAFileAndFindIt()
    {
        using var created = await _client.PostAsJsonAsync(
            $"{V1}/tags",
            new TagInput("Vacation", Color: "teal", Aliases: ["Holiday trip"]),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        var tag = (await created.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!;

        using var tagged = await _client.PostAsJsonAsync(
            $"{V1}/file-tags",
            new FileTagChange(["Media/Holiday 2020.mp4"], Add: [tag.Id]),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, tagged.StatusCode);

        var fileTags = await GetAsync<FileTags>(
            $"{V1}/file-tags?path=" + Uri.EscapeDataString("Media/Holiday 2020.mp4")
        );
        var listing = await GetAsync<DirectoryListing>($"{V1}/browse?path=Media");
        var results = await GetAsync<SearchResults>($"{V1}/search?q=" + Uri.EscapeDataString("t:\"holiday trip\""));
        var found = await GetAsync<TagSearchResults>($"{V1}/tags?q=vac");
        var config = await GetAsync<ClientConfig>($"{V1}/config");

        Assert.AreEqual("Vacation", fileTags.Tags.Single().Name);
        Assert.AreEqual("teal", listing.Items.Single(i => i.Name == "Holiday 2020.mp4").Tags!.Single().Color);
        Assert.IsEmpty(listing.Items.Single(i => i.Name == "Episode 2.mkv").Tags!);
        CollectionAssert.AreEqual(new[] { "Media/Holiday 2020.mp4" }, results.Items.Select(i => i.Path).ToArray());
        Assert.AreEqual(1, found.Matches.Single().FileCount);
        Assert.IsTrue(config.TagColors.Any(c => c.Slug == "teal"));
    }

    [TestMethod]
    public async Task TagsTheFilesOfAFolderTreeAndOfASearch()
    {
        using var folder = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/scope",
            new ScopeTagChange("RepeatedDir", Recursive: true, Add: [BuiltInTags.Favorite]),
            Json,
            Token
        );
        var tree = await GetAsync<ScopeTags>($"{V1}/file-tags/scope?path=RepeatedDir&recursive=true");
        var own = await GetAsync<ScopeTags>($"{V1}/file-tags/scope?path=RepeatedDir");
        using var search = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/scope",
            new ScopeTagChange("RepeatedDir", Query: "rdfile1", Remove: [BuiltInTags.Favorite]),
            Json,
            Token
        );
        var found = await GetAsync<ScopeTags>($"{V1}/file-tags/scope?path=&q=t%3Afavorite");
        using var missing = await _client.GetAsync($"{V1}/file-tags/scope?path=Nowhere", Token);
        using var noTag = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/scope",
            new ScopeTagChange("Media"),
            Json,
            Token
        );

        Assert.AreEqual(HttpStatusCode.OK, folder.StatusCode);
        Assert.AreEqual(6, (await folder.Content.ReadFromJsonAsync<ScopeTagChangeResult>(Json, Token))!.Added);
        Assert.AreEqual((6, 6), (tree.Files, tree.Tags.Single().FileCount));
        Assert.AreEqual(2, own.Files);
        Assert.AreEqual(2, (await search.Content.ReadFromJsonAsync<ScopeTagChangeResult>(Json, Token))!.Removed);
        Assert.AreEqual(new TagScope("", Query: "t:favorite"), found.Scope);
        Assert.AreEqual(4, found.Files);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noTag.StatusCode);
    }

    [TestMethod]
    public async Task TagEndpointsReportProblems()
    {
        using var invalid = await _client.PostAsJsonAsync($"{V1}/tags", new TagInput(" "), Json, Token);
        using var builtIn = await _client.DeleteAsync($"{V1}/tags/{BuiltInTags.Favorite}", Token);
        using var missing = await _client.GetAsync($"{V1}/tags/9999", Token);
        using var outside = await _client.PostAsJsonAsync(
            $"{V1}/file-tags",
            new FileTagChange(["../index.db"], Add: [BuiltInTags.Favorite]),
            Json,
            Token
        );
        using var noFile = await _client.GetAsync($"{V1}/file-tags?path=Media", Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, builtIn.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, noFile.StatusCode);
    }

    [TestMethod]
    public async Task TagManagerRoutesCreateEditAndDeleteATag()
    {
        // What the tag manager and editor dialogs do, through HTTP.
        using var created = await _client.PostAsJsonAsync(
            $"{V1}/tags",
            new TagInput("Kitty", Aliases: ["Cat"]),
            Json,
            Token
        );
        var tag = (await created.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!;
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.AreEqual($"{V1}/tags/{tag.Id}", created.Headers.Location!.OriginalString);

        using var updated = await _client.PutAsJsonAsync(
            $"{V1}/tags/{tag.Id}",
            new TagInput("Cat", Color: "orange", ParentIds: [BuiltInTags.Meta], DisambiguationId: BuiltInTags.Meta),
            Json,
            Token
        );
        var edited = (await updated.Content.ReadFromJsonAsync<TagDetails>(Json, Token))!;
        Assert.AreEqual(HttpStatusCode.OK, updated.StatusCode);
        Assert.AreEqual("Cat (Meta Tags)", edited.DisplayName);
        Assert.IsEmpty(edited.Aliases);

        using var deleted = await _client.DeleteAsync($"{V1}/tags/{tag.Id}", Token);
        using var again = await _client.DeleteAsync($"{V1}/tags/{tag.Id}", Token);
        using var gone = await _client.GetAsync($"{V1}/tags/{tag.Id}", Token);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, again.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [TestMethod]
    public async Task TagEditsAnswerWithTheFieldInError()
    {
        var a = (
            await (
                await _client.PostAsJsonAsync($"{V1}/tags", new TagInput("A"), Json, Token)
            ).Content.ReadFromJsonAsync<TagDetails>(Json, Token)
        )!;
        var b = (
            await (
                await _client.PostAsJsonAsync($"{V1}/tags", new TagInput("B", ParentIds: [a.Id]), Json, Token)
            ).Content.ReadFromJsonAsync<TagDetails>(Json, Token)
        )!;

        using var loop = await _client.PutAsJsonAsync(
            $"{V1}/tags/{a.Id}",
            new TagInput("A", ParentIds: [b.Id]),
            Json,
            Token
        );
        using var color = await _client.PostAsJsonAsync($"{V1}/tags", new TagInput("C", Color: "plaid"), Json, Token);
        using var missing = await _client.PutAsJsonAsync($"{V1}/tags/9999", new TagInput("Ghost"), Json, Token);
        using var noBody = await _client.PostAsync(
            $"{V1}/tags",
            new StringContent("", System.Text.Encoding.UTF8, "application/json"),
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, loop.StatusCode);
        // The client shows the first message of `errors` (api.service.ts).
        Assert.Contains("parentIds", await loop.Content.ReadAsStringAsync(Token));
        Assert.Contains("“B” already inherits from this tag", await loop.Content.ReadAsStringAsync(Token));
        Assert.Contains("\"color\"", await color.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, noBody.StatusCode);
    }

    [TestMethod]
    public async Task TagSearchLimitIsKeptInRange()
    {
        for (var i = 0; i < 3; i++)
        {
            using (await _client.PostAsJsonAsync($"{V1}/tags", new TagInput($"Tag {i}"), Json, Token)) { }
        }

        var zero = await GetAsync<TagSearchResults>($"{V1}/tags?limit=0");
        var negative = await GetAsync<TagSearchResults>($"{V1}/tags?limit=-5");
        var huge = await GetAsync<TagSearchResults>($"{V1}/tags?limit=1000000");
        var byDefault = await GetAsync<TagSearchResults>($"{V1}/tags?q=tag");

        Assert.HasCount(1, zero.Matches);
        Assert.HasCount(1, negative.Matches);
        Assert.HasCount(6, huge.Matches);
        // The three, and the built-in "Meta Tags".
        Assert.HasCount(4, byDefault.Matches);
        using var notANumber = await _client.GetAsync($"{V1}/tags?limit=lots", Token);
        Assert.AreEqual(HttpStatusCode.BadRequest, notANumber.StatusCode);
    }

    [TestMethod]
    public async Task ViewedFilesFeedTheSidebarUntilTheHistoryIsCleared()
    {
        using (
            await _client.PostAsJsonAsync(
                $"{V1}/file-tags",
                new FileTagChange(["Media/photo.jpg"], Add: [BuiltInTags.Favorite]),
                Json,
                Token
            )
        ) { }

        using var viewed = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/viewed",
            new ViewedFile("Media/photo.jpg"),
            Json,
            Token
        );
        using var notAFile = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/viewed",
            new ViewedFile("Media"),
            Json,
            Token
        );
        using var outside = await _client.PostAsJsonAsync(
            $"{V1}/file-tags/viewed",
            new ViewedFile("../index.db"),
            Json,
            Token
        );
        var sidebar = await GetAsync<TagSidebar>($"{V1}/tags/sidebar");

        Assert.AreEqual(HttpStatusCode.NoContent, viewed.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, notAFile.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, outside.StatusCode);
        Assert.IsTrue(sidebar.HistoryEnabled);
        Assert.AreEqual("Favorite", sidebar.Viewed.Single().Tag.Name);
        Assert.IsEmpty(sidebar.Popular, "Most popular is off by default");

        using var cleared = await _client.DeleteAsync($"{V1}/tags/history", Token);
        Assert.AreEqual(HttpStatusCode.NoContent, cleared.StatusCode);
        Assert.IsEmpty((await GetAsync<TagSidebar>($"{V1}/tags/sidebar")).Viewed);
    }

    [TestMethod]
    public async Task TaggingASelectionAnswersWithEveryFilesTags()
    {
        using var response = await _client.PostAsJsonAsync(
            $"{V1}/file-tags",
            new FileTagChange(
                ["Media/photo.jpg", "RFile1.txt", "Media/photo.jpg"],
                Add: [BuiltInTags.Favorite, BuiltInTags.Archived],
                Remove: [BuiltInTags.Archived]
            ),
            Json,
            Token
        );
        var result = (await response.Content.ReadFromJsonAsync<FileTagChangeResult>(Json, Token))!;

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        CollectionAssert.AreEqual(
            new[] { "Media/photo.jpg", "RFile1.txt" },
            result.Files.Select(f => f.Path).ToArray()
        );
        Assert.AreEqual(4, result.Added);
        Assert.IsTrue(result.Files.All(f => f.Groups.Single().Category!.Name == "Meta Tags"));

        using var tooMany = await _client.PostAsJsonAsync(
            $"{V1}/file-tags",
            new FileTagChange(
                Enumerable.Repeat("RFile1.txt", TagService.MaxFilesPerChange + 1).ToArray(),
                Add: [BuiltInTags.Favorite]
            ),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("\"paths\"", await tooMany.Content.ReadAsStringAsync(Token));
    }

    private async Task<T> GetAsync<T>(string url) =>
        await _client.GetFromJsonAsync<T>(url, Json, Token) ?? throw new AssertFailedException($"{url} returned null.");
}
