using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Tests.FileTagging;

/// <summary>
/// The tags themselves (<see cref="TaggingTests"/>): built-in tags, names, values, parents, disambiguations, edits
/// refused, deletes.
/// </summary>
public sealed partial class TaggingTests
{
    [TestMethod]
    public async Task NewLibrariesHaveTheBuiltInTags()
    {
        var all = (await Tags.SearchAsync(null, 100, TestContext.CancellationToken)).Matches;

        CollectionAssert.AreEqual(new[] { "Archived", "Favorite", "Meta Tags" }, all.Select(t => t.Name).ToArray());
        var archived = all.Single(t => t.Id == BuiltInTags.Archived);
        Assert.IsTrue(archived.IsHidden);
        Assert.IsTrue(archived.IsBuiltIn);
        CollectionAssert.AreEqual(new[] { "Archive" }, archived.Aliases.ToArray());
        Assert.AreEqual("Meta Tags", archived.Parents.Single().Name);
        Assert.IsTrue(all.Single(t => t.Id == BuiltInTags.Meta).IsCategory);
    }

    [TestMethod]
    public async Task DisambiguationParentIsShownAfterTheName()
    {
        var fnaf = await CreateAsync(new TagInput("Five Nights at Freddy's", Shorthand: "FNAF"));
        var freddy = await CreateAsync(new TagInput("Freddy", ParentIds: [fnaf.Id], DisambiguationId: fnaf.Id));
        var orphan = await CreateAsync(new TagInput("Freddy", DisambiguationId: fnaf.Id));

        Assert.AreEqual("Freddy (FNAF)", freddy.DisplayName);
        // The disambiguation tag must be a parent: otherwise it is dropped, as in TagStudio.
        Assert.IsNull(orphan.DisambiguationId);
        Assert.AreEqual("Freddy", orphan.DisplayName);
    }

    [TestMethod]
    public async Task RefusesParentsThatWouldMakeALoop()
    {
        var a = await CreateAsync(new TagInput("A"));
        var b = await CreateAsync(new TagInput("B", ParentIds: [a.Id]));
        var c = await CreateAsync(new TagInput("C", ParentIds: [b.Id]));

        var loop = await Tags.UpdateAsync(a.Id, new TagInput("A", ParentIds: [c.Id]), TestContext.CancellationToken);
        var self = await Tags.UpdateAsync(a.Id, new TagInput("A", ParentIds: [a.Id]), TestContext.CancellationToken);

        Assert.AreEqual(TagEditStatus.Invalid, loop.Status);
        Assert.AreEqual(TagEditStatus.Invalid, self.Status);
    }

    [TestMethod]
    public async Task UpdateReplacesAliasesAndParents()
    {
        var animal = await CreateAsync(new TagInput("Animal"));
        var pet = await CreateAsync(new TagInput("Pet"));
        var cat = await CreateAsync(new TagInput("Cat", Aliases: ["Kitty", "Feline"], ParentIds: [animal.Id]));

        var updated = await Tags.UpdateAsync(
            cat.Id,
            new TagInput(" Cat ", Color: "orange", Aliases: ["Feline", " Kitten ", "kitten"], ParentIds: [pet.Id]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(TagEditStatus.Ok, updated.Status);
        Assert.AreEqual("Cat", updated.Tag!.Name);
        Assert.AreEqual("orange", updated.Tag.Color);
        CollectionAssert.AreEqual(new[] { "Feline", "Kitten" }, updated.Tag.Aliases.ToArray());
        CollectionAssert.AreEqual(new[] { "Pet" }, updated.Tag.Parents.Select(p => p.Name).ToArray());
        Assert.AreEqual(
            TagEditStatus.Invalid,
            (await Tags.UpdateAsync(cat.Id, new TagInput("Cat", Color: "plaid"), TestContext.CancellationToken)).Status
        );
    }

    [TestMethod]
    public async Task DeletingATagUnlinksItEverywhere()
    {
        var parent = await CreateAsync(new TagInput("Parent", Shorthand: "P"));
        var tag = await CreateAsync(new TagInput("Doomed", Aliases: ["Gone"], ParentIds: [parent.Id]));
        var child = await CreateAsync(new TagInput("Child", ParentIds: [tag.Id], DisambiguationId: tag.Id));
        await TagAsync(["RFile1.txt"], tag.Id);

        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(tag.Id, TestContext.CancellationToken));

        Assert.IsNull(await Tags.GetAsync(tag.Id, TestContext.CancellationToken));
        var orphan = await Tags.GetAsync(child.Id, TestContext.CancellationToken);
        Assert.IsEmpty(orphan!.Parents);
        Assert.IsNull(orphan.DisambiguationId);
        Assert.IsEmpty((await Tags.GetFileTagsAsync("RFile1.txt", TestContext.CancellationToken))!.Tags);
        Assert.AreEqual(
            TagDeleteStatus.BuiltIn,
            await Tags.DeleteAsync(BuiltInTags.Favorite, TestContext.CancellationToken)
        );
        Assert.AreEqual(TagDeleteStatus.NotFound, await Tags.DeleteAsync(tag.Id, TestContext.CancellationToken));
    }

    /* ---------- Deleting tags that files use ---------- */

    [TestMethod]
    public async Task DeletingATagUsedByManyFilesKeepsTheFilesAndTheirOtherTags()
    {
        await ScanAsync("Media");
        var doomed = await CreateAsync(new TagInput("Doomed"));
        var keep = await CreateAsync(new TagInput("Keep"));
        string[] media = ["Media/photo.jpg", "Media/Episode 2.mkv", "Media/Episode 10.mkv", "Media/Holiday 2020.mp4"];
        await TagAsync(media, doomed.Id, keep.Id);
        await TagAsync(["Media/photo.jpg"], BuiltInTags.Favorite);
        await using var db = await CreateDbAsync();
        var files = await db.Files.CountAsync(TestContext.CancellationToken);

        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(doomed.Id, TestContext.CancellationToken));

        Assert.AreEqual(files, await db.Files.CountAsync(TestContext.CancellationToken));
        Assert.IsEmpty(await SearchNamesAsync("t:doomed"));
        Assert.HasCount(4, await SearchNamesAsync("t:keep"));
        Assert.AreEqual(4, (await Tags.GetAsync(keep.Id, TestContext.CancellationToken))!.FileCount);
        CollectionAssert.AreEqual(
            new[] { "Favorite", "Keep" },
            (await Tags.GetFileTagsAsync("Media/photo.jpg", TestContext.CancellationToken))!
                .Tags.Select(t => t.Name)
                .ToArray()
        );
        Assert.AreEqual(5, await db.FileTags.CountAsync(TestContext.CancellationToken));
        Assert.IsEmpty(await SearchNamesAsync("special:untagged", "Media"));
    }

    [TestMethod]
    public async Task DeletingAParentKeepsItsChildrenAndTheirFiles()
    {
        var animal = await CreateAsync(new TagInput("Animal"));
        var pet = await CreateAsync(new TagInput("Pet"));
        var cat = await CreateAsync(new TagInput("Cat", ParentIds: [animal.Id, pet.Id]));
        await TagAsync(["Media/photo.jpg"], cat.Id);
        await TagAsync(["RFile1.txt"], animal.Id);

        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(animal.Id, TestContext.CancellationToken));

        // The child keeps its other parent and its files; the files tagged with the parent itself lose that tag.
        CollectionAssert.AreEqual(
            new[] { "Pet" },
            (await Tags.GetAsync(cat.Id, TestContext.CancellationToken))!.Parents.Select(p => p.Name).ToArray()
        );
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:cat"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:pet"));
        Assert.IsEmpty(await SearchNamesAsync("t:animal"));
        Assert.IsEmpty((await Tags.GetFileTagsAsync("RFile1.txt", TestContext.CancellationToken))!.Tags);
    }

    [TestMethod]
    public async Task DeletingAChildKeepsItsParentAndTheParentsFiles()
    {
        var animal = await CreateAsync(new TagInput("Animal"));
        var cat = await CreateAsync(new TagInput("Cat", ParentIds: [animal.Id]));
        await TagAsync(["Media/photo.jpg"], cat.Id);
        await TagAsync(["RFile1.txt"], animal.Id);

        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(cat.Id, TestContext.CancellationToken));

        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:animal"));
        Assert.IsEmpty((await Tags.SearchAsync("animal", 10, TestContext.CancellationToken)).Descendants);
    }

    [TestMethod]
    public async Task BuiltInTagsCanBeEditedButNotDeleted()
    {
        await TagAsync(["RFile1.txt"], BuiltInTags.Favorite);

        var updated = await Tags.UpdateAsync(
            BuiltInTags.Favorite,
            new TagInput("Starred", Color: "yellow", ParentIds: [BuiltInTags.Meta]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(TagEditStatus.Ok, updated.Status);
        Assert.IsTrue(updated.Tag!.IsBuiltIn);
        Assert.AreEqual(
            TagDeleteStatus.BuiltIn,
            await Tags.DeleteAsync(BuiltInTags.Favorite, TestContext.CancellationToken)
        );
        Assert.AreEqual(
            TagDeleteStatus.BuiltIn,
            await Tags.DeleteAsync(BuiltInTags.Meta, TestContext.CancellationToken)
        );
        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:starred"));
        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, await SearchNamesAsync("t:\"meta tags\""));
    }

    [TestMethod]
    public async Task ParentsAreValidated()
    {
        var a = await CreateAsync(new TagInput("A"));
        var b = await CreateAsync(new TagInput("B", ParentIds: [a.Id]));
        var c = await CreateAsync(new TagInput("C", ParentIds: [a.Id]));
        var d = await CreateAsync(new TagInput("D", ParentIds: [b.Id, c.Id]));

        // A loop through either branch of the diamond, or a parent that doesn't exist.
        var loop = await Tags.UpdateAsync(a.Id, new TagInput("A", ParentIds: [d.Id]), TestContext.CancellationToken);
        var unknown = await Tags.CreateAsync(new TagInput("E", ParentIds: [a.Id, 999]), TestContext.CancellationToken);
        // Siblings and a repeated parent are fine.
        var sibling = await Tags.UpdateAsync(
            b.Id,
            new TagInput("B", ParentIds: [a.Id, c.Id, c.Id]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(TagEditStatus.Invalid, loop.Status);
        Assert.IsTrue(loop.Errors!.ContainsKey("parentIds"));
        Assert.AreEqual(TagEditStatus.Invalid, unknown.Status);
        Assert.IsTrue(unknown.Errors!.ContainsKey("parentIds"));
        Assert.AreEqual(TagEditStatus.Ok, sibling.Status);
        CollectionAssert.AreEquivalent(new[] { "A", "C" }, sibling.Tag!.Parents.Select(p => p.Name).ToArray());
        Assert.HasCount(
            4,
            (await Tags.SearchAsync(null, 100, TestContext.CancellationToken)).Matches.Where(t => !t.IsBuiltIn).ToList()
        );
    }

    [TestMethod]
    public async Task DisambiguationIsDroppedWithItsParent()
    {
        var fnaf = await CreateAsync(new TagInput("Five Nights at Freddy's", Shorthand: "FNAF"));
        var mercury = await CreateAsync(new TagInput("Queen"));
        var freddy = await CreateAsync(
            new TagInput("Freddy", ParentIds: [fnaf.Id, mercury.Id], DisambiguationId: fnaf.Id)
        );
        Assert.AreEqual("Freddy (FNAF)", freddy.DisplayName);

        var switched = await UpdateAsync(
            freddy.Id,
            new TagInput("Freddy", ParentIds: [fnaf.Id, mercury.Id], DisambiguationId: mercury.Id)
        );
        var dropped = await UpdateAsync(
            freddy.Id,
            new TagInput("Freddy", ParentIds: [fnaf.Id], DisambiguationId: mercury.Id)
        );

        Assert.AreEqual("Freddy (Queen)", switched.DisplayName);
        Assert.IsNull(dropped.DisambiguationId);
        Assert.AreEqual("Freddy", dropped.DisplayName);
    }

    /* ---------- Tag validation ---------- */

    [TestMethod]
    [DataRow("", null, null, "name")]
    [DataRow("   ", null, null, "name")]
    [DataRow("Ok", null, "plaid", "color")]
    [DataRow("Ok", "S", null, null)]
    public async Task ValidatesTagValues(string name, string? shorthand, string? color, string? invalidField)
    {
        var result = await Tags.CreateAsync(
            new TagInput(name, Shorthand: shorthand, Color: color),
            TestContext.CancellationToken
        );

        if (invalidField is null)
        {
            Assert.AreEqual(TagEditStatus.Ok, result.Status);
        }
        else
        {
            Assert.AreEqual(TagEditStatus.Invalid, result.Status);
            Assert.IsTrue(result.Errors!.ContainsKey(invalidField));
        }
    }

    [TestMethod]
    public async Task LimitsTheLengthOfNames()
    {
        var tooLong = new string('x', SfeDbContext.MaxTagNameLength + 1);
        var longest = new string('x', SfeDbContext.MaxTagNameLength);

        Assert.IsTrue(
            (await Tags.CreateAsync(new TagInput(tooLong), TestContext.CancellationToken)).Errors!.ContainsKey("name")
        );
        Assert.IsTrue(
            (
                await Tags.CreateAsync(new TagInput("A", Shorthand: tooLong), TestContext.CancellationToken)
            ).Errors!.ContainsKey("shorthand")
        );
        Assert.IsTrue(
            (
                await Tags.CreateAsync(new TagInput("A", Aliases: ["ok", tooLong]), TestContext.CancellationToken)
            ).Errors!.ContainsKey("aliases")
        );
        Assert.AreEqual(
            TagEditStatus.Ok,
            (
                await Tags.CreateAsync(
                    new TagInput(longest, Shorthand: longest, Aliases: [longest]),
                    TestContext.CancellationToken
                )
            ).Status
        );
    }

    [TestMethod]
    public async Task EditingOrDeletingAMissingTagReportsIt()
    {
        Assert.AreEqual(
            TagEditStatus.NotFound,
            (await Tags.UpdateAsync(999, new TagInput("Ghost"), TestContext.CancellationToken)).Status
        );
        Assert.AreEqual(TagDeleteStatus.NotFound, await Tags.DeleteAsync(999, TestContext.CancellationToken));
        Assert.IsNull(await Tags.GetAsync(999, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task TagsMayShareANameAndADisambiguationTellsThemApart()
    {
        var fnaf = await CreateAsync(new TagInput("Five Nights at Freddy's", Shorthand: "FNAF"));
        var queen = await CreateAsync(new TagInput("Queen"));
        var bear = await CreateAsync(new TagInput("Freddy", ParentIds: [fnaf.Id], DisambiguationId: fnaf.Id));
        var singer = await CreateAsync(new TagInput("Freddy", ParentIds: [queen.Id], DisambiguationId: queen.Id));
        await TagAsync(["Media/photo.jpg"], bear.Id);
        await TagAsync(["RFile1.txt"], singer.Id);

        var found = await Tags.SearchAsync("freddy", 10, TestContext.CancellationToken);

        CollectionAssert.AreEquivalent(
            new[] { "Freddy (FNAF)", "Freddy (Queen)" },
            found.Matches.Where(t => t.Name == "Freddy").Select(t => t.DisplayName).ToArray()
        );
        // The name finds both; their parents tell them apart.
        CollectionAssert.AreEquivalent(new[] { "photo.jpg", "RFile1.txt" }, await SearchNamesAsync("t:freddy"));
        CollectionAssert.AreEqual(new[] { "photo.jpg" }, await SearchNamesAsync("t:freddy t:fnaf"));
        CollectionAssert.AreEqual(
            new[] { "Freddy (Queen)" },
            (await Tags.GetFileTagsAsync("RFile1.txt", TestContext.CancellationToken))!
                .Tags.Select(t => t.DisplayName)
                .ToArray()
        );
    }

    [TestMethod]
    public async Task BlankOptionalValuesAreStoredAsNone()
    {
        var created = await CreateAsync(
            new TagInput(
                $"  {new string('x', SfeDbContext.MaxTagNameLength)}  ",
                Shorthand: "   ",
                Color: "  ",
                Aliases: ["", "  ", null!, " Real "]
            )
        );

        Assert.AreEqual(SfeDbContext.MaxTagNameLength, created.Name.Length);
        Assert.IsNull(created.Shorthand);
        Assert.IsNull(created.Color);
        CollectionAssert.AreEqual(new[] { "Real" }, created.Aliases.ToArray());
    }

    [TestMethod]
    public async Task ChangingTheCaseOfAnAliasKeepsTheNewCase()
    {
        var tag = await CreateAsync(new TagInput("Cat", Aliases: ["kitty"]));

        var updated = await UpdateAsync(tag.Id, new TagInput("Cat", Aliases: ["Kitty"]));

        CollectionAssert.AreEqual(new[] { "Kitty" }, updated.Aliases.ToArray());
        await using var db = await CreateDbAsync();
        Assert.AreEqual(1, await db.TagAliases.CountAsync(a => a.TagId == tag.Id, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ATagCannotBeItsOwnDisambiguation()
    {
        var parent = await CreateAsync(new TagInput("Parent"));
        var tag = await CreateAsync(new TagInput("Tag", ParentIds: [parent.Id]));

        var updated = await UpdateAsync(tag.Id, new TagInput("Tag", ParentIds: [parent.Id], DisambiguationId: tag.Id));

        Assert.IsNull(updated.DisambiguationId);
        Assert.AreEqual("Tag", updated.DisplayName);
    }

    [TestMethod]
    public async Task ARefusedEditChangesNothing()
    {
        var a = await CreateAsync(new TagInput("A"));
        var b = await CreateAsync(new TagInput("B", Aliases: ["Bee"], ParentIds: [a.Id]));

        var loop = await Tags.UpdateAsync(
            a.Id,
            new TagInput("A renamed", Aliases: ["new"], ParentIds: [b.Id]),
            TestContext.CancellationToken
        );

        Assert.AreEqual(TagEditStatus.Invalid, loop.Status);
        var unchanged = (await Tags.GetAsync(a.Id, TestContext.CancellationToken))!;
        Assert.AreEqual("A", unchanged.Name);
        Assert.IsEmpty(unchanged.Aliases);
        Assert.IsEmpty(unchanged.Parents);
    }

    [TestMethod]
    public async Task ATagCreatedAgainAfterADeleteStartsWithoutFiles()
    {
        var first = await CreateAsync(new TagInput("Phoenix"));
        await TagAsync(["RFile1.txt"], first.Id);
        Assert.AreEqual(TagDeleteStatus.Deleted, await Tags.DeleteAsync(first.Id, TestContext.CancellationToken));

        var again = await CreateAsync(new TagInput("Phoenix"));

        Assert.AreNotEqual(first.Id, again.Id);
        Assert.AreEqual(0, again.FileCount);
        Assert.IsEmpty(await SearchNamesAsync("t:phoenix"));
    }
}
