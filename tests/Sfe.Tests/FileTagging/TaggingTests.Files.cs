using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// Tagging files (<see cref="TaggingTests"/>): changes to a selection, a folder or a search, limits and checks, file
/// counts, the tags of a file grouped by category.
/// </summary>
public sealed partial class TaggingTests
{
    [TestMethod]
    public async Task TaggingAFileThatIsNotIndexedIndexesOnlyThatFile()
    {
        var result = await TagAsync(["ChildDir/AFile1.txt"], BuiltInTags.Favorite);

        Assert.AreEqual(1, result.Added);
        await using var db = await CreateDbAsync();
        // Not the whole folder, which could hold a million files.
        Assert.AreEqual(
            _library.FullPath("ChildDir/AFile1.txt"),
            (await db.Files.SingleAsync(TestContext.CancellationToken)).FullName
        );
        Assert.AreEqual(
            _library.FullPath("ChildDir"),
            (await db.Directories.SingleAsync(TestContext.CancellationToken)).FullName
        );
        CollectionAssert.AreEqual(new[] { "AFile1.txt" }, await SearchNamesAsync("t:favorite"));

        // A later scan of the folder adds the other files to the same folder row.
        await ScanAsync("ChildDir");
        Assert.AreEqual(2, await db.Files.CountAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AddingAndRemovingTagsIsIdempotent()
    {
        var first = await TagAsync(["RFile1.txt", "RFile2"], BuiltInTags.Favorite);
        var again = await TagAsync(["RFile1.txt"], BuiltInTags.Favorite);
        var (removed, _) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["RFile2", "RFile1.txt"], Remove: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(2, first.Added);
        Assert.AreEqual(0, again.Added);
        Assert.AreEqual(2, removed!.Removed);
        Assert.IsTrue(removed.Files.All(f => f.Tags.Count == 0));
    }

    [TestMethod]
    public async Task TagsFilesFromSeveralFoldersAtOnce()
    {
        // The client's selection can span folders (search results); some files already have one of the tags.
        var beach = await CreateAsync(new TagInput("Beach"));
        await TagAsync(["Media/photo.jpg"], beach.Id);
        await ScanAsync("Media");
        string[] selection = ["Media/photo.jpg", "Media/Episode 2.mkv", "ChildDir/AFile1.txt", "RFile1.txt"];

        var added = await TagAsync(selection, beach.Id, BuiltInTags.Favorite);
        var (removed, _) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["Media/photo.jpg", "RFile1.txt"], Remove: [beach.Id]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(7, added.Added);
        CollectionAssert.AreEqual(selection, added.Files.Select(f => f.Path).ToArray());
        Assert.IsTrue(added.Files.All(f => f.Tags.Count == 2));
        Assert.AreEqual(2, removed!.Removed);
        CollectionAssert.AreEquivalent(new[] { "Episode 2.mkv", "AFile1.txt" }, await SearchNamesAsync("t:beach"));
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 2.mkv", "AFile1.txt", "RFile1.txt" },
            await SearchNamesAsync("t:favorite")
        );
    }

    [TestMethod]
    public async Task TaggingAFolderIndexesItAndTagsOnlyItsOwnFilesUnlessRecursive()
    {
        // Nothing indexed yet: the folder is indexed first.
        var own = await ChangeScopeAsync(new ScopeTagChange("RepeatedDir", Add: [BuiltInTags.Favorite]));
        var tree = await ChangeScopeAsync(
            new ScopeTagChange("RepeatedDir/", Recursive: true, Add: [BuiltInTags.Favorite])
        );
        var summary = await Scope.GetTagsAsync(
            new TagScope("RepeatedDir", Recursive: true),
            TestContext.CancellationToken
        );
        var direct = await Scope.GetTagsAsync(new TagScope("RepeatedDir/ChildDir"), TestContext.CancellationToken);

        Assert.AreEqual((2, 2), (own.Files, own.Added));
        Assert.AreEqual(new TagScope("RepeatedDir", Recursive: true), tree.Scope);
        Assert.AreEqual((6, 4), (tree.Files, tree.Added));
        Assert.AreEqual(6, summary!.Files);
        Assert.AreEqual((BuiltInTags.Favorite, 6), (summary.Tags.Single().Tag.Id, summary.Tags.Single().FileCount));
        Assert.AreEqual(2, direct!.Files);
        CollectionAssert.AreEquivalent(
            new[] { "RDFile1.txt", "RDFile2.txt", "AFile1.txt", "AFile2", "RDFile1.txt", "RDFile2.txt" },
            await SearchNamesAsync("t:favorite")
        );
        // Not the folders next to it.
        Assert.IsEmpty(await SearchNamesAsync("t:favorite", "ChildDir"));

        var removed = await ChangeScopeAsync(
            new ScopeTagChange("RepeatedDir/RepeatedDir", Remove: [BuiltInTags.Favorite])
        );
        Assert.AreEqual((2, 0, 2), (removed.Files, removed.Added, removed.Removed));
        Assert.AreEqual(
            4,
            (await Scope.GetTagsAsync(new TagScope("RepeatedDir", Recursive: true), TestContext.CancellationToken))!
                .Tags.Single()
                .FileCount
        );
    }

    [TestMethod]
    public async Task TaggingSearchResultsReachesEveryMatchEvenWhenTheChangeAltersTheMatches()
    {
        var watched = await CreateAsync(new TagInput("Watched"));
        await ScanAsync("");
        await TagAsync(["Media/Episode 2.mkv"], watched.Id);
        await TagAsync(["Media/Episode 10.mkv"], BuiltInTags.Archived);

        // The search excludes the tag it adds; the archived episode is hidden from it, so it is left alone.
        var scope = new TagScope("Media", Query: "e:mkv e:mp4 -t:watched");
        var before = await Scope.GetTagsAsync(scope, TestContext.CancellationToken);
        var result = await ChangeScopeAsync(
            new ScopeTagChange("Media", Recursive: true, Query: " e:mkv e:mp4 -t:watched ", Add: [watched.Id])
        );

        Assert.AreEqual(1, before!.Files);
        Assert.IsEmpty(before.Tags);
        Assert.AreEqual(new TagScope("Media", Query: "e:mkv e:mp4 -t:watched"), result.Scope);
        Assert.AreEqual((1, 1), (result.Files, result.Added));
        CollectionAssert.AreEquivalent(
            new[] { "Holiday 2020.mp4", "Episode 2.mkv" },
            await SearchNamesAsync("t:watched")
        );

        var all = await ChangeScopeAsync(
            new ScopeTagChange("", Query: "t:watched", Add: [BuiltInTags.Favorite], Remove: [watched.Id])
        );
        Assert.AreEqual((2, 2, 2), (all.Files, all.Added, all.Removed));
        CollectionAssert.AreEquivalent(
            new[] { "Holiday 2020.mp4", "Episode 2.mkv" },
            await SearchNamesAsync("t:favorite")
        );
    }

    [TestMethod]
    public async Task TaggingAScopeRejectsMissingTagsAndFolders()
    {
        var nothing = await Scope.ChangeAsync(new ScopeTagChange("Media"), TestContext.CancellationToken);
        var unknown = await Scope.ChangeAsync(
            new ScopeTagChange("Media", Remove: [999]),
            TestContext.CancellationToken
        );
        var file = await Scope.ChangeAsync(
            new ScopeTagChange("Media/photo.jpg", Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );
        var outside = await Scope.ChangeAsync(
            new ScopeTagChange("..", Query: "x", Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(ScopeTagStatus.Invalid, nothing.Status);
        Assert.IsTrue(unknown.Errors!.ContainsKey("remove"));
        Assert.AreEqual(ScopeTagStatus.NotFound, file.Status);
        Assert.AreEqual(ScopeTagStatus.NotFound, outside.Status);
        Assert.IsNull(await Scope.GetTagsAsync(new TagScope("Missing folder"), TestContext.CancellationToken));
        await using var db = await CreateDbAsync();
        Assert.AreEqual(0, await db.Files.CountAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task RejectsUnknownTagsAndPathsOutsideTheLibrary()
    {
        var (_, unknownTag) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["RFile1.txt"], Add: [999]),
            TestContext.CancellationToken
        );
        var (_, outside) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["../index.db"], Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );
        var (_, folder) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["Media"], Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );

        Assert.IsTrue(unknownTag!.ContainsKey("add"));
        Assert.IsTrue(outside!.ContainsKey("paths"));
        Assert.IsTrue(folder!.ContainsKey("paths"));
    }

    [TestMethod]
    public async Task FileTagsAreGroupedByCategory()
    {
        var character = await CreateAsync(new TagInput("Character", IsCategory: true));
        var shrek = await CreateAsync(new TagInput("Shrek", ParentIds: [character.Id]));
        var swamp = await CreateAsync(new TagInput("Swamp"));
        await TagAsync(["Media/photo.jpg"], shrek.Id, swamp.Id, BuiltInTags.Favorite, character.Id);

        var tags = (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!;

        CollectionAssert.AreEqual(
            new[] { "Character", "Favorite", "Shrek", "Swamp" },
            tags.Tags.Select(t => t.Name).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "Character", "Meta Tags", null },
            tags.Groups.Select(g => g.Category?.Name).ToArray()
        );
        CollectionAssert.AreEqual(new[] { "Character", "Shrek" }, tags.Groups[0].Tags.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Favorite" }, tags.Groups[1].Tags.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Swamp" }, tags.Groups[2].Tags.Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public async Task TagsSurviveARescanAndGoAwayWithTheirFile()
    {
        await ScanAsync("");
        await TagAsync(["Media/photo.jpg", "RFile1.txt"], BuiltInTags.Favorite);
        File.Delete(_library.FullPath("RFile1.txt"));

        await ScanAsync("");

        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:favorite"));
        await using var db = await CreateDbAsync();
        Assert.AreEqual(1, await db.FileTags.CountAsync(TestContext.CancellationToken));
    }

    /* ---------- Adding and removing tags ---------- */

    [TestMethod]
    public async Task AddsAndRemovesTagsInOneChange()
    {
        var old = await CreateAsync(new TagInput("Old"));
        var keep = await CreateAsync(new TagInput("Keep"));
        var fresh = await CreateAsync(new TagInput("New"));
        await TagAsync(["RFile1.txt", "RFile2"], old.Id, keep.Id);

        var result = await ChangeAsync(new FileTagChange(["RFile1.txt", "RFile2"], Add: [fresh.Id], Remove: [old.Id]));

        Assert.AreEqual(2, result.Added);
        Assert.AreEqual(2, result.Removed);
        Assert.IsTrue(result.Files.All(f => f.Tags.Select(t => t.Name).SequenceEqual(["Keep", "New"])));
        Assert.IsEmpty(await SearchNamesAsync("t:old"));
        CollectionAssert.AreEquivalent(new[] { "RFile1.txt", "RFile2" }, await SearchNamesAsync("t:new t:keep"));
    }

    [TestMethod]
    public async Task AddingAndRemovingTheSameTagAddsIt()
    {
        var result = await ChangeAsync(
            new FileTagChange(["RFile1.txt"], Add: [BuiltInTags.Favorite], Remove: [BuiltInTags.Favorite])
        );

        Assert.AreEqual(1, result.Added);
        Assert.AreEqual(0, result.Removed);
        Assert.AreEqual("Favorite", result.Files.Single().Tags.Single().Name);
    }

    [TestMethod]
    public async Task RemovingATagOnlyTouchesTheFilesThatHaveIt()
    {
        var tag = await CreateAsync(new TagInput("Partial"));
        await TagAsync(["RFile1.txt"], tag.Id, BuiltInTags.Favorite);
        await TagAsync(["RFile2"], BuiltInTags.Favorite);

        var result = await ChangeAsync(
            new FileTagChange(["RFile1.txt", "RFile2", "100%_done[1].txt"], Remove: [tag.Id])
        );
        var again = await ChangeAsync(new FileTagChange(["RFile1.txt"], Remove: [tag.Id]));

        Assert.AreEqual(1, result.Removed);
        Assert.AreEqual(0, again.Removed);
        CollectionAssert.AreEqual(new[] { "Favorite" }, result.Files[0].Tags.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Favorite" }, result.Files[1].Tags.Select(t => t.Name).ToArray());
        Assert.IsEmpty(result.Files[2].Tags);
        CollectionAssert.AreEquivalent(new[] { "RFile1.txt", "RFile2" }, await SearchNamesAsync("t:favorite"));
    }

    [TestMethod]
    public async Task RemovingTheLastTagMakesAFileUntaggedAgain()
    {
        await ScanAsync("ChildDir");
        await TagAsync(["ChildDir/AFile1.txt"], BuiltInTags.Favorite);
        CollectionAssert.AreEqual(new[] { "AFile2" }, await SearchNamesAsync("special:untagged", "ChildDir"));

        await ChangeAsync(new FileTagChange(["ChildDir/AFile1.txt"], Remove: [BuiltInTags.Favorite]));

        CollectionAssert.AreEquivalent(
            new[] { "AFile1.txt", "AFile2" },
            await SearchNamesAsync("special:untagged", "ChildDir")
        );
        Assert.IsEmpty(await SearchNamesAsync("-special:untagged", "ChildDir"));
    }

    [TestMethod]
    public async Task TagsAThousandFilesAtOnce()
    {
        var paths = Enumerable.Range(0, TagService.MaxFilesPerChange).Select(i => $"Bulk/file{i:D4}.txt").ToArray();
        foreach (var path in paths)
            _library.AddFile(path, 1);
        var bulk = await CreateAsync(new TagInput("Bulk"));

        var added = await TagAsync(paths, bulk.Id, BuiltInTags.Favorite);
        var again = await TagAsync(paths, bulk.Id, BuiltInTags.Favorite);

        Assert.AreEqual(2 * paths.Length, added.Added);
        Assert.AreEqual(0, again.Added);
        Assert.HasCount(paths.Length, added.Files);
        CollectionAssert.AreEqual(paths, added.Files.Select(f => f.Path).ToArray());
        Assert.AreEqual(paths.Length, (await Tags.GetAsync(bulk.Id, TestContext.CancellationToken))!.FileCount);
        Assert.AreEqual(paths.Length, await CountFoundAsync("t:bulk t:favorite", "Bulk"));

        // Massive removal from every other file.
        var half = paths.Where((_, i) => i % 2 == 0).ToArray();
        var removed = await ChangeAsync(new FileTagChange(half, Remove: [bulk.Id]));

        Assert.AreEqual(half.Length, removed.Removed);
        Assert.AreEqual(
            paths.Length - half.Length,
            (await Tags.GetAsync(bulk.Id, TestContext.CancellationToken))!.FileCount
        );
        Assert.AreEqual(paths.Length - half.Length, await CountFoundAsync("t:bulk", "Bulk"));
        Assert.AreEqual(half.Length, await CountFoundAsync("t:favorite -t:bulk", "Bulk"));
        await using var db = await CreateDbAsync();
        Assert.AreEqual(
            paths.Length + paths.Length - half.Length,
            await db.FileTags.CountAsync(TestContext.CancellationToken)
        );
    }

    [TestMethod]
    public async Task RefusesMoreFilesThanTheLimitAndChangesNothing()
    {
        var paths = Enumerable
            .Range(0, TagService.MaxFilesPerChange + 1)
            .Select(i => i % 2 == 0 ? "RFile1.txt" : "RFile2")
            .ToArray();

        var (result, errors) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(paths, Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );

        Assert.IsNull(result);
        Assert.IsTrue(errors!.ContainsKey("paths"));
        await using var db = await CreateDbAsync();
        Assert.AreEqual(0, await db.FileTags.CountAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ValidatesTheChangeBeforeTaggingAnything()
    {
        var (_, empty) = await Tags.ChangeFileTagsAsync(
            new FileTagChange([], Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );
        var (_, missing) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["RFile1.txt", "Nope.txt"], Add: [BuiltInTags.Favorite]),
            TestContext.CancellationToken
        );
        var (_, unknownRemoval) = await Tags.ChangeFileTagsAsync(
            new FileTagChange(["RFile1.txt"], Add: [BuiltInTags.Favorite], Remove: [999]),
            TestContext.CancellationToken
        );

        Assert.IsTrue(empty!.ContainsKey("paths"));
        Assert.IsTrue(missing!.ContainsKey("paths"));
        Assert.IsTrue(unknownRemoval!.ContainsKey("remove"));
        // The valid file of the rejected changes wasn't tagged.
        Assert.IsEmpty((await Tags.GetFileTagsAsync("RFile1.txt", TestContext.CancellationToken))!.Tags);
    }

    [TestMethod]
    public async Task RepeatedPathsAndTagsCountOnce()
    {
        var result = await ChangeAsync(
            new FileTagChange(["RFile1.txt", "RFile1.txt"], Add: [BuiltInTags.Favorite, BuiltInTags.Favorite])
        );

        Assert.AreEqual(1, result.Added);
        Assert.AreEqual("RFile1.txt", result.Files.Single().Path);
        Assert.AreEqual(1, (await Tags.GetAsync(BuiltInTags.Favorite, TestContext.CancellationToken))!.FileCount);
    }

    [TestMethod]
    public async Task FileCountsFollowEveryChange()
    {
        var tag = await CreateAsync(new TagInput("Counted"));
        Assert.AreEqual(0, tag.FileCount);

        await TagAsync(["RFile1.txt", "RFile2", "Media/photo.jpg"], tag.Id);
        Assert.AreEqual(3, (await Tags.GetAsync(tag.Id, TestContext.CancellationToken))!.FileCount);

        await ChangeAsync(new FileTagChange(["RFile2"], Remove: [tag.Id]));
        Assert.AreEqual(2, (await Tags.GetAsync(tag.Id, TestContext.CancellationToken))!.FileCount);
        Assert.AreEqual(
            2,
            (await Tags.SearchAsync("counted", 10, TestContext.CancellationToken)).Matches.Single().FileCount
        );
    }

    [TestMethod]
    public async Task ATagIsGroupedUnderEveryCategoryItInherits()
    {
        var people = await CreateAsync(new TagInput("People", IsCategory: true));
        var music = await CreateAsync(new TagInput("Music", IsCategory: true));
        var singer = await CreateAsync(new TagInput("Singer", ParentIds: [people.Id]));
        var freddie = await CreateAsync(new TagInput("Freddie Mercury", ParentIds: [singer.Id, music.Id]));
        await TagAsync(["Media/photo.jpg"], freddie.Id);

        var groups = (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!.Groups;

        CollectionAssert.AreEqual(new[] { "Music", "People" }, groups.Select(g => g.Category!.Name).ToArray());
        Assert.IsTrue(groups.All(g => g.Tags.Single().Name == "Freddie Mercury"));
    }

    [TestMethod]
    public async Task MakingATagACategoryRegroupsTheFilesTags()
    {
        var people = await CreateAsync(new TagInput("People"));
        var alice = await CreateAsync(new TagInput("Alice", ParentIds: [people.Id]));
        await TagAsync(["Media/photo.jpg"], alice.Id);
        Assert.IsNull(
            (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!.Groups.Single().Category
        );

        await UpdateAsync(people.Id, new TagInput("People", IsCategory: true));
        var grouped = (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!.Groups;
        Assert.AreEqual("People", grouped.Single().Category!.Name);

        // Deleting the category puts its tags back in the default group.
        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(people.Id, TestContext.CancellationToken));
        var regrouped = (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!.Groups;
        Assert.IsNull(regrouped.Single().Category);
        Assert.AreEqual("Alice", regrouped.Single().Tags.Single().Name);
    }

    [TestMethod]
    public async Task TagsFilesWithUnicodeAndSpecialCharactersInTheirPaths()
    {
        string[] odd =
        [
            $"SpecialDir/{TestLibrary.SpecialFolder}/SFРусский.txt",
            "SpecialDir/SDEspañol",
            "100%_done[1].txt",
        ];

        var result = await TagAsync(odd, BuiltInTags.Favorite);

        CollectionAssert.AreEqual(odd, result.Files.Select(f => f.Path).ToArray());
        CollectionAssert.AreEquivalent(
            new[] { "SFРусский.txt", "SDEspañol", "100%_done[1].txt" },
            await SearchNamesAsync("t:favorite")
        );
        Assert.AreEqual(
            "Favorite",
            (await Tags.GetFileTagsAsync(odd[0], TestContext.CancellationToken))!.Tags.Single().Name
        );
    }

    [TestMethod]
    public async Task FileTagsOfAMissingOrOutsidePathAreNotFound()
    {
        Assert.IsNull(await Tags.GetFileTagsAsync("Nope.txt", TestContext.CancellationToken));
        Assert.IsNull(await Tags.GetFileTagsAsync("../index.db", TestContext.CancellationToken));
        Assert.IsNull(await Tags.GetFileTagsAsync("Media", TestContext.CancellationToken));
        Assert.IsNull(await Tags.GetFileTagsAsync(null, TestContext.CancellationToken));
        // A file that exists but was never indexed has no tags yet.
        Assert.IsEmpty((await Tags.GetFileTagsAsync("RFile2", TestContext.CancellationToken))!.Tags);
    }

    [TestMethod]
    public async Task AChangeWithNothingToAddOrRemoveOnlyReportsTheTags()
    {
        await TagAsync(["RFile1.txt"], BuiltInTags.Favorite);

        var result = await ChangeAsync(new FileTagChange(["RFile1.txt", "RFile2"]));

        Assert.AreEqual(0, result.Added);
        Assert.AreEqual(0, result.Removed);
        Assert.AreEqual("Favorite", result.Files[0].Tags.Single().Name);
        Assert.IsEmpty(result.Files[1].Tags);
    }
}
