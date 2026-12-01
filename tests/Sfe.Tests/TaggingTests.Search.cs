using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests;

/// <summary>
/// Searching by tags and searching tags (<see cref="TaggingTests"/>): parents, untagged, hidden tags, names like the
/// search syntax, the tag search's order and limit, renames and hides seen by searches.
/// </summary>
public sealed partial class TaggingTests
{
    [TestMethod]
    public async Task SearchingForAParentFindsFilesTaggedWithItsDescendants()
    {
        // docs/tags.md: Jinx < Arcane < League of Legends; Zander < Arcane.
        var lol = await CreateAsync(new TagInput("League of Legends", Shorthand: "LoL", Aliases: ["League"]));
        var arcane = await CreateAsync(new TagInput("Arcane", ParentIds: [lol.Id]));
        var jinx = await CreateAsync(
            new TagInput("Jinx Piltover", Shorthand: "Jinx", Aliases: ["Jinxy"], ParentIds: [lol.Id, arcane.Id])
        );
        var zander = await CreateAsync(new TagInput("Zander Zanderson", ParentIds: [arcane.Id]));

        await TagAsync(["Media/photo.jpg"], jinx.Id);
        await TagAsync(["Media/Episode 2.mkv"], zander.Id);
        await TagAsync(["Media/Episode 10.mkv"], lol.Id);

        CollectionAssert.AreEquivalent(new[] { "photo.jpg", "Episode 2.mkv" }, await SearchNamesAsync("t:Arcane"));
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 2.mkv", "Episode 10.mkv" },
            await SearchNamesAsync("t:\"League of Legends\"")
        );
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 2.mkv", "Episode 10.mkv" },
            await SearchNamesAsync("tag:lol")
        );
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 2.mkv", "Episode 10.mkv" },
            await SearchNamesAsync("t:League_of_Legends")
        );
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:jinxy"));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("t:arcane -t:jinx"));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("episode t:arcane"));
        // Zander inherits from LoL through Arcane.
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 2.mkv", "Episode 10.mkv" },
            await SearchNamesAsync("t:jinx, t:lol e:mkv")
        );
        CollectionAssert.AreEquivalent(
            new[] { "photo.jpg", "Episode 10.mkv" },
            await SearchNamesAsync("t:jinx, t:lol -t:arcane")
        );
        Assert.IsEmpty(await SearchNamesAsync("t:nobody"));
    }

    [TestMethod]
    public async Task UntaggedFindsFilesWithoutTags()
    {
        await ScanAsync("Media");
        await TagAsync(["Media/photo.jpg"], BuiltInTags.Favorite);

        CollectionAssert.AreEquivalent(
            new[] { "Episode 10.mkv", "Episode 2.mkv", "Holiday 2020.mp4" },
            await SearchNamesAsync("special:untagged", "Media")
        );
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("-special:untagged", "Media"));
    }

    [TestMethod]
    public async Task FilesWithAHiddenTagOnlyShowUpWhenTheSearchAsksForIt()
    {
        await ScanAsync("Media");
        await TagAsync(["Media/Episode 2.mkv"], BuiltInTags.Archived);

        CollectionAssert.AreEqual(new[] { "Episode 10.mkv" }, await SearchNamesAsync("episode"));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("t:archived"));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("episode t:archive"));
        // Searching for the parent of a hidden tag is asking for it too.
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("t:meta"));
    }

    [TestMethod]
    public async Task TagSearchPrefersNamesStartingWithTheText()
    {
        var franchise = await CreateAsync(new TagInput("Movie Franchise"));
        await CreateAsync(new TagInput("Shrek (Movie Franchise)", ParentIds: [franchise.Id]));
        await CreateAsync(new TagInput("Shrek", ParentIds: [franchise.Id]));
        await CreateAsync(new TagInput("Big Shrek Energy"));
        await CreateAsync(new TagInput("Ogre", Aliases: ["Shrekkish"]));

        var results = await Tags.SearchAsync("shrek", 100, TestContext.CancellationToken);
        var franchiseResults = await Tags.SearchAsync("franchise", 100, TestContext.CancellationToken);

        CollectionAssert.AreEqual(
            new[] { "Shrek", "Ogre", "Shrek (Movie Franchise)", "Big Shrek Energy" },
            results.Matches.Select(t => t.Name).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "Movie Franchise", "Shrek (Movie Franchise)" },
            franchiseResults.Matches.Select(t => t.Name).ToArray()
        );
        CollectionAssert.AreEqual(new[] { "Shrek" }, franchiseResults.Descendants.Select(t => t.Name).ToArray());
    }

    /* ---------- Parents ---------- */

    [TestMethod]
    public async Task EveryAncestorFindsTheFilesOfADeepHierarchy()
    {
        var ids = new List<int>();
        for (var level = 1; level <= 5; level++)
        {
            ids.Add(
                (await CreateAsync(new TagInput($"Level {level}", ParentIds: ids.Count > 0 ? [ids[^1]] : null))).Id
            );
        }

        await TagAsync(["RFile1.txt"], ids[^1]);
        await TagAsync(["RFile2"], ids[2]);

        for (var level = 1; level <= 3; level++)
        {
            CollectionAssert.AreEquivalent(
                new[] { "RFile1.txt", "RFile2" },
                await SearchNamesAsync($"t:level_{level}"),
                $"Level {level}"
            );
        }

        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:\"level 4\""));
        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:\"level 5\""));
        CollectionAssert.AreEqual(new[] { "RFile2" }, await SearchNamesAsync("t:\"level 1\" -t:\"level 4\""));
        Assert.HasCount(4, (await Tags.SearchAsync("level 1", 100, TestContext.CancellationToken)).Descendants);
    }

    [TestMethod]
    public async Task AFileIsFoundOnceThroughSeveralParents()
    {
        // A diamond: Child inherits from Left and Right, which both inherit from Top.
        var top = await CreateAsync(new TagInput("Top"));
        var left = await CreateAsync(new TagInput("Left", ParentIds: [top.Id]));
        var right = await CreateAsync(new TagInput("Right", ParentIds: [top.Id]));
        var child = await CreateAsync(new TagInput("Child", ParentIds: [left.Id, right.Id]));
        await TagAsync(["Media/photo.jpg"], child.Id, left.Id);

        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:top"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:left"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:right"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:left t:right, t:top"));
        CollectionAssert.AreEquivalent(new[] { "Left", "Right" }, child.Parents.Select(p => p.Name).ToArray());
    }

    [TestMethod]
    public async Task ChangingParentsChangesWhatSearchesFind()
    {
        var animal = await CreateAsync(new TagInput("Animal"));
        var plant = await CreateAsync(new TagInput("Plant"));
        var cactus = await CreateAsync(new TagInput("Cactus"));
        await TagAsync(["Media/photo.jpg"], cactus.Id);
        Assert.IsEmpty(await SearchNamesAsync("t:plant"));

        // Adding a parent later makes the files tagged before findable through it.
        await UpdateAsync(cactus.Id, new TagInput("Cactus", ParentIds: [plant.Id]));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:plant"));

        // Moving it under another parent.
        await UpdateAsync(cactus.Id, new TagInput("Cactus", ParentIds: [animal.Id]));
        Assert.IsEmpty(await SearchNamesAsync("t:plant"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:animal"));

        // Removing every parent: only its own name finds it.
        await UpdateAsync(cactus.Id, new TagInput("Cactus"));
        Assert.IsEmpty(await SearchNamesAsync("t:animal"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:cactus"));
        // Parent edits never touch the file links.
        CollectionAssert.AreEqual(
            new[] { "Cactus" },
            (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!
                .Tags.Select(t => t.Name)
                .ToArray()
        );
    }

    /* ---------- Tag manager edge cases ---------- */

    [TestMethod]
    public async Task TagsWithQuotesInTheirNamesAreFoundAsTheClientSearchesForThem()
    {
        // A search term cannot hold a double quote: the client drops them (tags.ts tagQuery), the server ignores them.
        var vinyl = await CreateAsync(new TagInput("12\" Vinyl", Aliases: ["\"Twelve\""]));
        await TagAsync(["Media/photo.jpg"], vinyl.Id);

        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:\"12 Vinyl\""));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:12_Vinyl"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:twelve"));
        Assert.IsEmpty(await SearchNamesAsync("t:12"));
        Assert.AreEqual(
            vinyl.Id,
            (await Tags.SearchAsync("12\"", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
    }

    [TestMethod]
    public async Task TagsNamedLikeSearchSyntaxAreFoundByName()
    {
        string[] names = ["e:mp4", "-Minus", "Rock, Paper", "snake_case", "special:untagged", "*star", "s:>1mb"];
        var file = 0;
        string[] files =
        [
            "RFile1.txt",
            "RFile2",
            "Media/photo.jpg",
            "Media/Episode 2.mkv",
            "Media/Episode 10.mkv",
            "Media/Holiday 2020.mp4",
            "100%_done[1].txt",
        ];
        foreach (var name in names)
            await TagAsync([files[file++]], (await CreateAsync(new TagInput(name))).Id);

        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:e:mp4"));
        CollectionAssert.AreEqual(new[] { "RFile2" }, await SearchNamesAsync("t:-Minus"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:\"Rock, Paper\""));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("t:snake_case"));
        CollectionAssert.AreEqual(new[] { "Episode 10.mkv" }, await SearchNamesAsync("t:special:untagged"));
        CollectionAssert.AreEqual(new[] { "Holiday 2020.mp4" }, await SearchNamesAsync("t:*star"));
        CollectionAssert.AreEqual(new[] { "100%_done[1].txt" }, await SearchNamesAsync("t:\"s:>1mb\""));
    }

    [TestMethod]
    public async Task TagSearchFindsTextAnywhereInNamesShorthandsAndAliasesWhateverTheCase()
    {
        var spanish = await CreateAsync(new TagInput("Ñandú Español", Shorthand: "ÑE"));
        var russian = await CreateAsync(new TagInput("Русский", Aliases: ["Russian language"]));
        var zalgo = await CreateAsync(new TagInput(TestLibrary.SpecialFolder));

        Assert.AreEqual(
            spanish.Id,
            (await Tags.SearchAsync("ñandú", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.AreEqual(
            spanish.Id,
            (await Tags.SearchAsync("ESPAÑOL", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.AreEqual(
            spanish.Id,
            (await Tags.SearchAsync("ñe", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.AreEqual(
            russian.Id,
            (await Tags.SearchAsync("русс", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.AreEqual(
            russian.Id,
            (await Tags.SearchAsync("LANGUAGE", 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.AreEqual(
            zalgo.Id,
            (await Tags.SearchAsync(TestLibrary.SpecialFolder, 10, TestContext.CancellationToken)).Matches.Single().Id
        );
        Assert.IsEmpty((await Tags.SearchAsync("klingon", 10, TestContext.CancellationToken)).Matches);
    }

    [TestMethod]
    public async Task BlankTagSearchListsEveryTagByNameUpToTheLimit()
    {
        await CreateAsync(new TagInput("banana"));
        await CreateAsync(new TagInput("Apple"));
        await CreateAsync(new TagInput("cherry", ParentIds: [BuiltInTags.Meta]));

        var all = await Tags.SearchAsync("   ", 100, TestContext.CancellationToken);
        var two = await Tags.SearchAsync(null, 2, TestContext.CancellationToken);

        CollectionAssert.AreEqual(
            new[] { "Apple", "Archived", "banana", "cherry", "Favorite", "Meta Tags" },
            all.Matches.Select(t => t.Name).ToArray()
        );
        Assert.IsEmpty(all.Descendants);
        CollectionAssert.AreEqual(new[] { "Apple", "Archived" }, two.Matches.Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public async Task TagSearchLimitCountsMatchesAndDescendantsTogether()
    {
        var fruit = await CreateAsync(new TagInput("Fruit"));
        var fruitcake = await CreateAsync(new TagInput("Fruitcake"));
        await CreateAsync(new TagInput("Apple", ParentIds: [fruit.Id]));
        await CreateAsync(new TagInput("Pear", ParentIds: [fruit.Id]));
        await CreateAsync(new TagInput("Slice", ParentIds: [fruitcake.Id]));

        var one = await Tags.SearchAsync("fruit", 1, TestContext.CancellationToken);
        var three = await Tags.SearchAsync("fruit", 3, TestContext.CancellationToken);
        var all = await Tags.SearchAsync("fruit", 100, TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "Fruit" }, one.Matches.Select(t => t.Name).ToArray());
        Assert.IsEmpty(one.Descendants);
        Assert.HasCount(2, three.Matches);
        Assert.HasCount(1, three.Descendants);
        CollectionAssert.AreEquivalent(
            new[] { "Apple", "Pear", "Slice" },
            all.Descendants.Select(t => t.Name).ToArray()
        );
    }

    [TestMethod]
    public async Task ATagIsListedOnceWhetherItMatchesOrInheritsFromSeveralMatches()
    {
        // "Cat food" matches by itself and inherits from "Cat"; "Kitten" inherits from both matches.
        var cat = await CreateAsync(new TagInput("Cat"));
        var catFood = await CreateAsync(new TagInput("Cat food", ParentIds: [cat.Id]));
        await CreateAsync(new TagInput("Kitten", ParentIds: [cat.Id, catFood.Id]));

        var results = await Tags.SearchAsync("cat", 100, TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "Cat", "Cat food" }, results.Matches.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Kitten" }, results.Descendants.Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public async Task RenamingATagChangesWhichSearchesFindItsFiles()
    {
        var tag = await CreateAsync(new TagInput("Holidy", Aliases: ["Vacation"]));
        await TagAsync(["Media/Holiday 2020.mp4"], tag.Id);

        await UpdateAsync(tag.Id, new TagInput("Holiday", Aliases: ["Vacation"]));

        Assert.IsEmpty(await SearchNamesAsync("t:holidy"));
        CollectionAssert.AreEqual(new[] { "Holiday 2020.mp4" }, await SearchNamesAsync("t:holiday"));
        CollectionAssert.AreEqual(new[] { "Holiday 2020.mp4" }, await SearchNamesAsync("t:vacation"));
        Assert.AreEqual(
            "Holiday",
            (await Tags.GetFileTagsAsync("Media/Holiday 2020.mp4", TestContext.CancellationToken))!.Tags.Single().Name
        );
    }

    [TestMethod]
    public async Task HidingATagLaterHidesItsFilesUntilItIsShownAgain()
    {
        await ScanAsync("Media");
        var secret = await CreateAsync(new TagInput("Secret"));
        await TagAsync(["Media/Episode 2.mkv"], secret.Id);
        CollectionAssert.AreEquivalent(new[] { "Episode 2.mkv", "Episode 10.mkv" }, await SearchNamesAsync("episode"));

        await UpdateAsync(secret.Id, new TagInput("Secret", IsHidden: true));
        CollectionAssert.AreEqual(new[] { "Episode 10.mkv" }, await SearchNamesAsync("episode"));
        CollectionAssert.AreEqual(new[] { "Episode 2.mkv" }, await SearchNamesAsync("episode t:secret"));
        // Excluding it is not asking for it.
        CollectionAssert.AreEqual(new[] { "Episode 10.mkv" }, await SearchNamesAsync("episode -t:secret"));

        await UpdateAsync(secret.Id, new TagInput("Secret"));
        CollectionAssert.AreEquivalent(new[] { "Episode 2.mkv", "Episode 10.mkv" }, await SearchNamesAsync("episode"));
    }
}
