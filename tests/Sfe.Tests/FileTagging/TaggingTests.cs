using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// Tag hierarchy, file tagging and tag search, after TagStudio's behavior (docs/tags.md, docs/search.md). This part:
/// the fixture, listings and search results carrying tags, the sidebar, the tables added to an older index.
/// </summary>
[TestClass]
public sealed partial class TaggingTests
{
    private TestLibrary _library = null!;
    private CoreServices _services = null!;

    public TestContext TestContext { get; set; } = null!;

    private TagService Tags => _services.Get<TagService>();

    private ScopeTagger Scope => _services.Get<ScopeTagger>();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _services = await CoreServices.CreateAsync(_library);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        await _services.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    public async Task SearchResultsAndListingsCarryTags()
    {
        await TagAsync(["Media/photo.jpg"], BuiltInTags.Favorite);

        var found = (
            await _services
                .Get<FileSearchService>()
                .SearchAsync(new SearchAsk { Query = "photo", Limit = 10 }, TestContext.CancellationToken)
        )!.Items.Single();
        var listing = _services.Get<Otools.Net.Sfe.Core.Library.LibraryBrowser>().List("Media", 0, 10)!;
        var listed = await Tags.AttachIndexDataAsync(listing.Items, TestContext.CancellationToken);

        Assert.AreEqual("Favorite", found.Tags!.Single().Name);
        Assert.AreEqual("Favorite", listed.Single(i => i.Name == "photo.jpg").Tags!.Single().Name);
        Assert.IsEmpty(listed.Single(i => i.Name == "Episode 2.mkv").Tags!);
    }

    [TestMethod]
    public async Task ListingsTellWhichFilesAndFoldersAreNotIndexed()
    {
        await ScanAsync("Media");
        _library.AddFile("Media/after the scan.jpg", 10);
        var browser = _services.Get<Otools.Net.Sfe.Core.Library.LibraryBrowser>();

        var root = await Tags.AttachIndexDataAsync(browser.List("", 0, 100)!.Items, TestContext.CancellationToken);
        var media = await Tags.AttachIndexDataAsync(
            browser.List("Media", 0, 100)!.Items,
            TestContext.CancellationToken
        );

        Assert.IsTrue(root.Single(i => i.Name == "Media").Indexed);
        Assert.IsFalse(root.Single(i => i.Name == "ChildDir").Indexed);
        Assert.IsFalse(root.Single(i => i.Name == "RFile1.txt").Indexed);
        Assert.IsTrue(media.Single(i => i.Name == "photo.jpg").Indexed);
        Assert.IsTrue(media.Single(i => i.Name == "Episode 2.mkv").Indexed);
        Assert.IsFalse(media.Single(i => i.Name == "after the scan.jpg").Indexed);
        Assert.IsEmpty(media.Single(i => i.Name == "after the scan.jpg").Tags!);
    }

    [TestMethod]
    public async Task ListingsCountTheIndexedItemsDirectlyInsideEachFolder()
    {
        await ScanAsync("RepeatedDir");
        _library.AddFile("RepeatedDir/after the scan.txt", 10);
        _library.AddFile("RepeatedDir/New folder/file.txt", 10);
        var browser = _services.Get<Otools.Net.Sfe.Core.Library.LibraryBrowser>();

        var root = await Tags.AttachIndexDataAsync(browser.List("", 0, 100)!.Items, TestContext.CancellationToken);
        var repeated = await Tags.AttachIndexDataAsync(
            browser.List("RepeatedDir", 0, 100)!.Items,
            TestContext.CancellationToken
        );

        // Two files and two folders: neither what was added since the scan nor the files of the sub-folders.
        Assert.AreEqual(4, root.Single(i => i.Name == "RepeatedDir").IndexedItems);
        Assert.IsNull(root.Single(i => i.Name == "ChildDir").IndexedItems);
        Assert.IsNull(root.Single(i => i.Name == "RFile1.txt").IndexedItems);
        Assert.AreEqual(2, repeated.Single(i => i.Name == "ChildDir").IndexedItems);
        Assert.IsNull(repeated.Single(i => i.Name == "New folder").IndexedItems);
    }

    [TestMethod]
    public async Task AddsTheTaggingTablesToAnExistingSqliteIndex()
    {
        TestLibrary.RequireSqlite();
        // The index as the version before tagging created it.
        await using (var db = await CreateDbAsync())
        {
            await db.Database.ExecuteSqlAsync($"DROP TABLE TagActivity", TestContext.CancellationToken);
            await db.Database.ExecuteSqlAsync($"DROP TABLE FileTags", TestContext.CancellationToken);
            await db.Database.ExecuteSqlAsync($"DROP TABLE TagParents", TestContext.CancellationToken);
            await db.Database.ExecuteSqlAsync($"DROP TABLE TagAliases", TestContext.CancellationToken);
            await db.Database.ExecuteSqlAsync($"DROP TABLE TagDefinitions", TestContext.CancellationToken);
        }

        await _services.Get<DatabaseInitializer>().InitializeAsync(TestContext.CancellationToken);

        Assert.HasCount(3, (await Tags.SearchAsync(null, 100, TestContext.CancellationToken)).Matches);
        Assert.AreEqual(1, (await TagAsync(["RFile1.txt"], BuiltInTags.Favorite)).Added);
        Assert.IsTrue(await Tags.RecordViewedAsync("RFile1.txt", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task SidebarListsPopularSearchedViewedAndRandomTags()
    {
        var created = new List<TagDetails>();
        for (var i = 1; i <= 12; i++)
            created.Add(await CreateAsync(new TagInput($"Tag {i:00}")));
        await ScanAsync("Media");
        // Usage: Tag 01 on 4 files, Tag 02 on 3, Tag 03 on 2, Tag 04 and Favorite on 1.
        await TagAsync(
            ["Media/photo.jpg", "Media/Episode 2.mkv", "Media/Episode 10.mkv", "Media/Holiday 2020.mp4"],
            created[0].Id
        );
        await TagAsync(["Media/photo.jpg", "Media/Episode 2.mkv", "Media/Episode 10.mkv"], created[1].Id);
        await TagAsync(["Media/photo.jpg", "Media/Episode 2.mkv"], created[2].Id);
        await TagAsync(["Media/photo.jpg"], created[3].Id, BuiltInTags.Favorite);
        await TagAsync(["RFile1.txt"], created[4].Id, created[5].Id);

        // Searches record the tags they name, not their descendants nor the negated ones; next pages don't count.
        await SearchNamesAsync("t:\"tag 07\"");
        await SearchNamesAsync("t:tag_08 -t:\"tag 09\"");
        await _services
            .Get<FileSearchService>()
            .SearchAsync(
                new SearchAsk
                {
                    Query = "t:\"tag 10\"",
                    After = "RFile1.txt",
                    Limit = 10,
                },
                TestContext.CancellationToken
            );
        Assert.IsTrue(await Tags.RecordViewedAsync("RFile1.txt", TestContext.CancellationToken));
        Assert.IsFalse(await Tags.RecordViewedAsync("Media", TestContext.CancellationToken));

        var sidebar = await Tags.GetSidebarAsync(TagSidebarTests.EveryList, TestContext.CancellationToken);

        CollectionAssert.AreEqual(
            new[] { "Tag 01", "Tag 02", "Tag 03", "Favorite", "Tag 04" },
            sidebar.Popular.Select(u => u.Tag.Name).ToArray()
        );
        CollectionAssert.AreEqual(new[] { 4, 3, 2, 1, 1 }, sidebar.Popular.Select(u => u.FileCount).ToArray());
        CollectionAssert.AreEquivalent(
            new[] { "Tag 07", "Tag 08" },
            sidebar.Searched.Select(u => u.Tag.Name).ToArray()
        );
        CollectionAssert.AreEquivalent(new[] { "Tag 05", "Tag 06" }, sidebar.Viewed.Select(u => u.Tag.Name).ToArray());
        Assert.HasCount(5, sidebar.Lucky);
        var shown = sidebar.Popular.Concat(sidebar.Searched).Concat(sidebar.Viewed).Select(u => u.Tag.Id).ToHashSet();
        Assert.IsFalse(sidebar.Lucky.Any(u => shown.Contains(u.Tag.Id)));
        Assert.HasCount(5, sidebar.Lucky.Select(u => u.Tag.Id).Distinct().ToList());

        // The most recent search comes first; deleting a tag takes it out of the lists.
        await SearchNamesAsync("t:\"tag 11\"");
        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(created[4].Id, TestContext.CancellationToken));
        var after = await Tags.GetSidebarAsync(TagSidebarTests.EveryList, TestContext.CancellationToken);
        Assert.AreEqual("Tag 11", after.Searched[0].Tag.Name);
        CollectionAssert.AreEqual(new[] { "Tag 06" }, after.Viewed.Select(u => u.Tag.Name).ToArray());
    }

    private async Task<TagDetails> UpdateAsync(int id, TagInput input)
    {
        var result = await Tags.UpdateAsync(id, input, TestContext.CancellationToken);
        Assert.AreEqual(
            TagEditStatus.Ok,
            result.Status,
            string.Join("; ", result.Errors?.SelectMany(e => e.Value) ?? [])
        );
        return result.Tag!;
    }

    private async Task<FileTagChangeResult> ChangeAsync(FileTagChange change)
    {
        var (result, errors) = await Tags.ChangeFileTagsAsync(change, TestContext.CancellationToken);
        Assert.IsNotNull(result, string.Join("; ", errors?.SelectMany(e => e.Value) ?? []));
        return result;
    }

    /// <summary>Number of results, reading every page.</summary>
    private async Task<int> CountFoundAsync(string query, string path)
    {
        var count = 0;
        string? after = null;
        do
        {
            var page = (
                await _services
                    .Get<FileSearchService>()
                    .SearchAsync(
                        new SearchAsk
                        {
                            Query = query,
                            Folder = path,
                            After = after,
                            Limit = 500,
                        },
                        TestContext.CancellationToken
                    )
            )!;
            count += page.Items.Count;
            after = page.Next;
        } while (after is not null);
        return count;
    }

    private async Task<TagDetails> CreateAsync(TagInput input)
    {
        var result = await Tags.CreateAsync(input, TestContext.CancellationToken);
        Assert.AreEqual(
            TagEditStatus.Ok,
            result.Status,
            string.Join("; ", result.Errors?.SelectMany(e => e.Value) ?? [])
        );
        return result.Tag!;
    }

    private async Task<FileTagChangeResult> TagAsync(string[] paths, params int[] tagIds)
    {
        var (result, errors) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(paths, Add: tagIds),
            TestContext.CancellationToken
        );
        Assert.IsNotNull(result, string.Join("; ", errors?.SelectMany(e => e.Value) ?? []));
        return result;
    }

    private async Task<ScopeTagChangeResult> ChangeScopeAsync(ScopeTagChange change)
    {
        var outcome = await Scope.ChangeAsync(change, TestContext.CancellationToken);
        Assert.AreEqual(
            ScopeTagStatus.Ok,
            outcome.Status,
            string.Join("; ", outcome.Errors?.SelectMany(e => e.Value) ?? [])
        );
        return outcome.Result!;
    }

    private async Task ScanAsync(string relative)
    {
        var progress = new ScanProgress();
        await _services
            .Get<DirectoryIndexer>()
            .IndexAsync(
                relative.Length == 0 ? _library.Root : _library.FullPath(relative),
                true,
                progress,
                TestContext.CancellationToken
            );
        Assert.AreEqual(0, progress.Errors);
    }

    private async Task<string[]> SearchNamesAsync(string query, string path = "") => (
            (
                await _services
                    .Get<FileSearchService>()
                    .SearchAsync(
                        new SearchAsk
                        {
                            Query = query,
                            Folder = path,
                            Limit = 100,
                        },
                        TestContext.CancellationToken
                    )
            ) ?? throw new AssertFailedException("Search scope not found.")
        ).Items.Select(i => i.Name).ToArray();

    private Task<SfeDbContext> CreateDbAsync() =>
        _services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(TestContext.CancellationToken);
}
