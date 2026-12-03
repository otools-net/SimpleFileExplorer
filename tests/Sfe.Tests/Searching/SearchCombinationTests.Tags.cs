using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// Tag terms (<see cref="SearchCombinationTests"/>): through parents, negated, untagged, hidden tags, with other
/// terms, scoped to a folder, and tag edits seen by searches.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("t:cat", Photo + "|" + RepeatedAFile1 + "|" + Episode2)]
    [DataRow("tag:CAT", Photo + "|" + RepeatedAFile1 + "|" + Episode2)]
    [DataRow("t:kitten", Episode2)]
    [DataRow("t:kitty", Episode2)]
    [DataRow("t:dog", Holiday + "|" + RFile1)]
    [DataRow("t:animal", Photo + "|" + RepeatedAFile1 + "|" + Episode2 + "|" + Holiday + "|" + RFile1)]
    [DataRow("t:vacation", Photo + "|" + Holiday)]
    [DataRow("t:vac", Photo + "|" + Holiday)]
    [DataRow("t:\"holiday trip\"", Photo + "|" + Holiday)]
    [DataRow("t:holiday_trip", Photo + "|" + Holiday)]
    [DataRow("t:\"science fiction\"", Episode10 + "|" + Episode2)]
    [DataRow("t:Science_Fiction", Episode10 + "|" + Episode2)]
    [DataRow("t:science", "")]
    [DataRow("t:nobody", "")]
    [DataRow("t:favorite", ChildAFile1)]
    [DataRow("t:\"meta tags\"", ChildAFile1 + "|" + RFile2)]
    public Task FindsByTagIncludingTheTagsInheritingFromIt(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("t:cat t:vacation", Photo)]
    [DataRow("t:cat, t:vacation", Photo + "|" + RepeatedAFile1 + "|" + Episode2 + "|" + Holiday)]
    [DataRow("t:animal -t:cat", Holiday + "|" + RFile1)]
    [DataRow("t:animal -t:kitten", Photo + "|" + RepeatedAFile1 + "|" + Holiday + "|" + RFile1)]
    [DataRow("t:\"science fiction\" -t:kitty", Episode10)]
    [DataRow("-t:animal e:mkv", Episode10)]
    [DataRow("*media -t:animal -t:vacation", Episode10)]
    [DataRow("-t:nobody episode", Episode10 + "|" + Episode2)]
    [DataRow("t:cat -t:cat", "")]
    [DataRow("t:dog t:cat", "")]
    public Task CombinesAndNegatesTags(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("special:untagged e:mkv", "")]
    [DataRow("*childdir special:untagged", ChildAFile2 + "|" + RepeatedAFile2)]
    [DataRow("special:untagged afile", ChildAFile2 + "|" + RepeatedAFile2)]
    [DataRow("*media -special:untagged", Photo + "|" + Holiday + "|" + Episode2 + "|" + Episode10)]
    [DataRow("-special:untagged -t:animal", Episode10 + "|" + ChildAFile1)]
    [DataRow("special:untagged t:cat", "")]
    [DataRow("special:untagged e:mkv, t:cat e:jpg", Photo)]
    public Task FindsUntaggedFiles(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task UntaggedAndTaggedSplitTheVisibleFiles()
    {
        var tagged = await SearchPathsAsync("-special:untagged");
        var untagged = await SearchPathsAsync("special:untagged");

        CollectionAssert.AreEquivalent(
            new[] { Photo, Holiday, Episode2, Episode10, RFile1, ChildAFile1, RepeatedAFile1 },
            tagged
        );
        Assert.HasCount(20 - tagged.Length, untagged);
        Assert.IsFalse(tagged.Intersect(untagged).Any());
    }

    [TestMethod]
    [DataRow("rfile", RFile1)]
    [DataRow("s:2kb", "")]
    [DataRow("s:2kb t:archived", RFile2)]
    [DataRow("t:archived", RFile2)]
    [DataRow("t:archive", RFile2)]
    [DataRow("rfile, t:archived", RFile1 + "|" + RFile2)]
    [DataRow("rfile -t:archived", RFile1)]
    [DataRow("-special:untagged rfile", RFile1)]
    public Task HiddenTagsOnlyShowUpWhenAsked(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("t:animal e:mkv", Episode2)]
    [DataRow("t:animal -e:mkv -e:txt", Photo + "|" + Holiday)]
    [DataRow("t:vacation w:>=1920 -s:>1mb", Photo)]
    [DataRow("t:\"science fiction\" -w:>0", Episode10)]
    [DataRow(
        "t:animal, t:\"science fiction\"",
        Photo + "|" + RepeatedAFile1 + "|" + Episode2 + "|" + Holiday + "|" + RFile1 + "|" + Episode10
    )]
    [DataRow("t:kitten, t:dog -e:mp4", Episode2 + "|" + RFile1)]
    [DataRow("t:cat afile", RepeatedAFile1)]
    [DataRow("t:favorite, t:cat afile", ChildAFile1 + "|" + RepeatedAFile1)]
    [DataRow("t:animal t:vacation -t:cat", Holiday)]
    [DataRow("t:cat t:kitten", Episode2)]
    [DataRow("t:cat t:cat", Photo + "|" + RepeatedAFile1 + "|" + Episode2)]
    [DataRow("t:animal -t:dog -t:cat", "")]
    [DataRow("-t:animal -special:untagged", Episode10 + "|" + ChildAFile1)]
    [DataRow(
        "special:untagged e:txt",
        Done
            + "|"
            + RDFile1
            + "|"
            + RDFile2
            + "|"
            + RepeatedRDFile1
            + "|"
            + RepeatedRDFile2
            + "|"
            + SDRussian
            + "|"
            + SFRussian
    )]
    [DataRow(
        "special:untagged -e:txt",
        ChildAFile2 + "|" + RepeatedAFile2 + "|" + SDEnglish + "|" + SDSpanish + "|" + SFEnglish + "|" + SFSpanish
    )]
    [DataRow("-special:untagged -e:txt", MediaFiles)]
    [DataRow("special:untagged w:>0", "")]
    [DataRow("special:untagged -special:untagged", "")]
    public Task CombinesTagsWithOtherTerms(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("t:\"meta tags\" -t:archived", ChildAFile1)]
    [DataRow("e:txt, t:archived", TextFiles + "|" + RFile2)]
    [DataRow("s:>1kb s:<4kb, t:archived", Photo + "|" + RFile2)]
    [DataRow("t:archived -s:2kb", "")]
    [DataRow("t:archived -e:txt", RFile2)]
    [DataRow("-t:archived", Visible)]
    [DataRow("-e:txt -e:con -e:mkv -e:mp4 -e:jpg, t:archived", NoExtension + "|" + RFile2)]
    public Task HiddenTagsShowUpInEveryAlternativeOnceOneAsksForThem(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task TagSearchesAreScopedToTheFolder()
    {
        CollectionAssert.AreEquivalent(new[] { Photo, Holiday, Episode2 }, await SearchPathsAsync("t:animal", "Media"));
        CollectionAssert.AreEquivalent(new[] { RepeatedAFile1 }, await SearchPathsAsync("t:cat", "RepeatedDir"));
        CollectionAssert.AreEquivalent(
            new[] { RepeatedAFile2 },
            await SearchPathsAsync("special:untagged afile", "RepeatedDir/ChildDir")
        );
        Assert.IsEmpty(await SearchPathsAsync("t:dog", "ChildDir"));
    }

    [TestMethod]
    public async Task ResultsCarryTheTagsSetOnTheFile()
    {
        var items = (
            await _services
                .Get<FileSearchService>()
                .SearchAsync(
                    new SearchAsk
                    {
                        Query = "t:animal",
                        Folder = "Media",
                        Limit = 100,
                    },
                    TestContext.CancellationToken
                )
        )!.Items;

        // The tags set on the file, not the parents they are found through.
        CollectionAssert.AreEquivalent(
            new[] { "Cat", "Vacation" },
            items.Single(i => i.Path == Photo).Tags!.Select(t => t.Name).ToArray()
        );
        CollectionAssert.AreEquivalent(
            new[] { "Kitten", "Science Fiction" },
            items.Single(i => i.Path == Episode2).Tags!.Select(t => t.Name).ToArray()
        );
    }

    [TestMethod]
    public async Task TagEditsChangeWhatSearchesFind()
    {
        var tags = _services.Get<TagService>();
        var vacation = (await tags.SearchAsync("vacation", 1, TestContext.CancellationToken)).Matches.Single();
        var dog = (await tags.SearchAsync("dog", 1, TestContext.CancellationToken)).Matches.Single();

        // Dog moves under Vacation: its files leave "Animal" and join "Vacation".
        Assert.AreEqual(
            TagEditStatus.Ok,
            (
                await tags.UpdateAsync(
                    dog.Id,
                    new TagInput("Dog", ParentIds: [vacation.Id]),
                    TestContext.CancellationToken
                )
            ).Status
        );
        CollectionAssert.AreEquivalent(new[] { Photo, RepeatedAFile1, Episode2 }, await SearchPathsAsync("t:animal"));
        CollectionAssert.AreEquivalent(new[] { Photo, Holiday, RFile1 }, await SearchPathsAsync("t:vacation"));

        // Renaming the shorthand: the old one finds nothing any more.
        Assert.AreEqual(
            TagEditStatus.Ok,
            (
                await tags.UpdateAsync(
                    vacation.Id,
                    new TagInput("Vacation", Shorthand: "Trip"),
                    TestContext.CancellationToken
                )
            ).Status
        );
        Assert.IsEmpty(await SearchPathsAsync("t:vac"));
        CollectionAssert.AreEquivalent(new[] { Photo, Holiday, RFile1 }, await SearchPathsAsync("t:trip"));

        // Hiding a tag hides the files it is set on from searches that don't ask for it.
        Assert.AreEqual(
            TagEditStatus.Ok,
            (
                await tags.UpdateAsync(
                    vacation.Id,
                    new TagInput("Vacation", IsHidden: true),
                    TestContext.CancellationToken
                )
            ).Status
        );
        CollectionAssert.AreEquivalent(new[] { RepeatedAFile1, Episode2 }, await SearchPathsAsync("t:animal"));
        CollectionAssert.AreEquivalent(new[] { Photo, Holiday, RFile1 }, await SearchPathsAsync("t:vacation"));
        // Asking for a child of a hidden tag is not asking for the hidden tag: Holiday is tagged Vacation itself.
        CollectionAssert.AreEquivalent(new[] { RFile1 }, await SearchPathsAsync("t:dog"));
    }
}
