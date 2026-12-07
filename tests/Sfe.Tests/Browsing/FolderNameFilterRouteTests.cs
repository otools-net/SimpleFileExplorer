using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// The folder listing's name filter (<c>GET api/browse?nameFilter=</c>, agents/docs/features/folder-filter.md):
/// names containing the text whatever their case and accents, taken literally, before paging and with every sort,
/// after folder rules, and the listing's changes seen. Alice is in Users, for whom SpecialDir is hidden and
/// RepeatedDir only leads to RepeatedDir/ChildDir.
/// </summary>
[TestClass]
public sealed class FolderNameFilterRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly (string, FolderLevel)[] Rules =
    [
        ("SpecialDir", FolderLevel.Hidden),
        ("RepeatedDir", FolderLevel.Hidden),
        ("RepeatedDir/ChildDir", FolderLevel.Read),
    ];

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _alice = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var users = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Users, Token))!.Id;
        var alice = new UserInput("alice", Password: "alice-password-1", GroupIds: [users]);
        await accounts.CreateUserAsync(alice, null, Token);
        var rules = _factory.Services.GetRequiredService<FolderRuleService>();
        foreach (var (path, level) in Rules)
        {
            var rule = new FolderRuleUpdate(path, FolderPrincipalRef.Group(users), level);
            Assert.AreEqual(AccessStatus.Ok, (await rules.SetAsync(tenant, rule, null, Token)).Status);
        }
        _alice = await ApiClients.SignInAsync(_factory, "alice", "alice-password-1", Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _alice?.Dispose();
        _admin?.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task NamesContainingTheTextAreKeptWhateverTheirCaseAndAccents()
    {
        var episodes = await BrowseAsync(_admin, "path=Media&nameFilter=EPISODE");
        var spanish = await BrowseAsync(_admin, "path=SpecialDir&nameFilter=espanol");
        var russian = await BrowseAsync(_admin, "path=SpecialDir&nameFilter=русский");
        var extension = await BrowseAsync(_admin, "path=Media&nameFilter=.MKV");

        CollectionAssert.AreEqual(new[] { "Episode 2.mkv", "Episode 10.mkv" }, Names(episodes));
        Assert.AreEqual((2, 0, 2), (episodes.Total, episodes.DirectoryCount, episodes.FileCount));
        CollectionAssert.AreEqual(new[] { "SDEspañol" }, Names(spanish));
        CollectionAssert.AreEqual(new[] { "SDРусский.txt" }, Names(russian));
        Assert.AreEqual(2, extension.Total, "the extension is part of the name");
    }

    [TestMethod]
    public async Task TheTextIsTakenAsTypedNotAsAPatternOrASearch()
    {
        var percent = await BrowseAsync(_admin, "nameFilter=" + Uri.EscapeDataString("%_done["));
        var star = await BrowseAsync(_admin, "nameFilter=" + Uri.EscapeDataString("R*"));
        var term = await BrowseAsync(_admin, "path=Media&nameFilter=" + Uri.EscapeDataString("e:mkv"));
        var empty = await BrowseAsync(_admin, "path=Media&nameFilter=");

        CollectionAssert.AreEqual(new[] { "100%_done[1].txt" }, Names(percent));
        Assert.AreEqual(0, star.Total);
        Assert.AreEqual(0, term.Total);
        Assert.AreEqual(4, empty.Total, "an empty filter keeps everything");
    }

    [TestMethod]
    public async Task PagesAndCountsAreThoseOfTheMatchesInEverySort()
    {
        for (var n = 1; n <= 7; n++)
            _library.AddFile($"Many/clip {n}.mp4", n * 1000);
        _library.AddFile("Many/notes.txt", 10);
        _library.AddFile("Many/Clips/inside.txt", 10);

        foreach (var sort in new[] { "name", "modified", "size", "type" })
        {
            foreach (var desc in new[] { false, true })
            {
                var query = $"path=Many&nameFilter=CLIP&sort={sort}&desc={desc}&limit=3";
                var all = await BrowseAsync(_admin, $"path=Many&sort={sort}&desc={desc}&limit=100");
                var pages = new List<LibraryItem>();
                for (var offset = 0; offset < 8; offset += 3)
                {
                    var page = await BrowseAsync(_admin, $"{query}&offset={offset}");
                    Assert.AreEqual((8, 1), (page.Total, page.DirectoryCount), $"{sort} {desc}");
                    pages.AddRange(page.Items);
                }
                var expected = all.Items.Where(i => i.Name.Contains("clip", StringComparison.OrdinalIgnoreCase));
                CollectionAssert.AreEqual(Names(expected), Names(pages), $"{sort} {desc}: the folder's order");
            }
        }
    }

    [TestMethod]
    public async Task FolderRulesStillHideWhatTheyHide()
    {
        var root = await BrowseAsync(_alice, "nameFilter=dir");
        var through = await BrowseAsync(_alice, "path=RepeatedDir&nameFilter=dir");
        var nothing = await BrowseAsync(_alice, "path=RepeatedDir&nameFilter=rdfile");

        CollectionAssert.AreEqual(new[] { "ChildDir", "RepeatedDir" }, Names(root));
        Assert.AreEqual((2, 2), (root.Total, root.DirectoryCount));
        CollectionAssert.AreEqual(new[] { "ChildDir" }, Names(through), "it only leads to ChildDir");
        Assert.AreEqual(0, nothing.Total);
    }

    [TestMethod]
    public async Task AFilteredListingSeesTheFoldersChanges()
    {
        var before = await BrowseAsync(_admin, "path=Media&nameFilter=episode");
        // The folder's last write changes: the listing kept is not reused, filter or not.
        _library.AddFile("Media/Episode 3.mkv", 1);

        var after = await BrowseAsync(_admin, "path=Media&nameFilter=episode");

        Assert.AreEqual(2, before.Total);
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv", "Episode 3.mkv", "Episode 10.mkv" }, Names(after));
    }

    [TestMethod]
    public async Task AFilterLongerThanAnyNameIsRefused()
    {
        using var response = await _admin.GetAsync(
            $"{V1}/browse?nameFilter={new string('a', NameFilter.MaxLength + 1)}",
            Token
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<DirectoryListing> BrowseAsync(HttpClient client, string query) =>
        await client.GetFromJsonAsync<DirectoryListing>($"{V1}/browse?{query}", Json, Token)
        ?? throw new AssertFailedException($"{query} returned null.");

    private static string[] Names(IEnumerable<LibraryItem> items) => [.. items.Select(i => i.Name)];

    private static string[] Names(DirectoryListing listing) => Names(listing.Items);
}
