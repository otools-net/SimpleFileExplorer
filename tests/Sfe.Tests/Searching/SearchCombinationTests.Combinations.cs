using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// Terms combined (<see cref="SearchCombinationTests"/>): intersections, alternatives, exclusions as their
/// complement, extensions, sizes and resolutions together, case, quotes, folders, and paging in every sort.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("episode s:>250kb t:\"science fiction\"", Episode10)]
    [DataRow("episode s:<250kb t:\"science fiction\"", Episode2)]
    [DataRow("*media -t:animal s:<1mb", Episode10)]
    [DataRow("afile1 -t:cat, e:mp4", ChildAFile1 + "|" + Holiday)]
    [DataRow("*repeateddir t:cat s:<1kb", RepeatedAFile1)]
    [DataRow("t:favorite, t:dog -rfile", ChildAFile1 + "|" + Holiday)]
    [DataRow("t:vac s:>1mb, t:kitty e:mkv, special:untagged s:2kb", Holiday + "|" + Episode2)]
    [DataRow("photo e:jpg s:3kb t:cat t:vac -t:dog -special:untagged", Photo)]
    [DataRow("photo e:jpg s:3kb t:cat t:vac -t:dog special:untagged", "")]
    [DataRow("photo e:mkv", "")]
    [DataRow("episode e:mkv -2 -t:nobody s:>=300kb", Episode10)]
    [DataRow("*Media e:mp4 holiday, *Media e:jpg photo", Holiday + "|" + Photo)]
    public Task CombinesEveryKindOfTerm(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task CombinationsGiveTheIntersectionOfTheirTerms()
    {
        // Every pair of terms (AND) finds exactly the files both terms find on their own; "a, b" (OR) their union.
        // ("*" is left out: it switches the whole query to full paths; so is a second "e:", OR-ed with the first.)
        string[] terms =
        [
            "episode",
            "-episode",
            "photo",
            "-afile",
            "e:mkv",
            "s:<1mb",
            "s:>250kb",
            "t:animal",
            "-t:cat",
            "t:vac",
            "special:untagged",
            "-special:untagged",
        ];
        var alone = new Dictionary<string, string[]>();
        foreach (var term in terms)
            alone[term] = await SearchPathsAsync(term);

        foreach (var a in terms)
        {
            foreach (var b in terms)
            {
                CollectionAssert.AreEquivalent(
                    alone[a].Intersect(alone[b]).ToArray(),
                    await SearchPathsAsync($"{a} {b}"),
                    $"“{a} {b}”"
                );
                CollectionAssert.AreEquivalent(
                    alone[a].Union(alone[b]).ToArray(),
                    await SearchPathsAsync($"{a}, {b}"),
                    $"“{a}, {b}”"
                );
            }
        }
    }

    [TestMethod]
    [DataRow("episode, photo", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("episode,photo", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow(", ,episode,, ", Episode10 + "|" + Episode2)]
    [DataRow("episode, episode", Episode10 + "|" + Episode2)]
    [DataRow("episode 2, episode 10", Episode2 + "|" + Episode10)]
    [DataRow("rfile1, afile1, sdenglish", RFile1 + "|" + ChildAFile1 + "|" + RepeatedAFile1 + "|" + SDEnglish)]
    [DataRow("nothing-like-this, photo", Photo)]
    [DataRow("e:mkv, s:>1mb", Episode10 + "|" + Episode2 + "|" + Holiday)]
    [DataRow("t:dog, e:jpg", Holiday + "|" + RFile1 + "|" + Photo)]
    [DataRow("t:vac, t:kitty, t:dog", Photo + "|" + Holiday + "|" + Episode2 + "|" + RFile1)]
    [DataRow("h:1080, h:720, h:3024", Holiday + "|" + Episode2 + "|" + Photo)]
    // AND binds tighter than OR: "a b, c" is "(a and b) or c".
    [DataRow("e:mkv s:>250kb, e:mp4", Episode10 + "|" + Holiday)]
    [DataRow("e:mkv, e:mp4 s:>1mb", Episode10 + "|" + Episode2 + "|" + Holiday)]
    [DataRow("e:mkv, e:mp4 s:<1mb", Episode10 + "|" + Episode2)]
    // A term or its negation: every visible file.
    [DataRow("-episode, episode", Visible)]
    [DataRow("t:cat, -t:cat", Visible)]
    [DataRow("e:txt, -e:txt", Visible)]
    [DataRow("w:>0, -w:>0", Visible)]
    [DataRow("s:<1kb, s:>=1kb", Visible)]
    [DataRow("t:favorite, -t:favorite", Visible)]
    [DataRow("special:untagged, -special:untagged", Visible)]
    public Task AlternativesFindTheFilesOfAnyOfThem(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("e:TXT", TextFiles)]
    [DataRow("e:.txt", TextFiles)]
    [DataRow("e:..txt", TextFiles)]
    [DataRow("e:tx", "")]
    [DataRow("e:xt", "")]
    [DataRow("e:txt e:con", TextFiles + "|" + SDEnglish + "|" + SFEnglish)]
    [DataRow("e:mp4 e:mkv e:jpg", MediaFiles)]
    [DataRow("e:mp4 e:mkv e:jpg -t:vacation", Episode2 + "|" + Episode10)]
    [DataRow("afile e:txt", ChildAFile1 + "|" + RepeatedAFile1)]
    [DataRow("afile -e:txt", ChildAFile2 + "|" + RepeatedAFile2)]
    [DataRow("sd e:con", SDEnglish)]
    [DataRow("e:con -english", "")]
    [DataRow(
        "e:txt e:con -rfile -afile -rdfile",
        Done + "|" + SDRussian + "|" + SFRussian + "|" + SDEnglish + "|" + SFEnglish
    )]
    [DataRow("e:txt -e:txt", "")]
    [DataRow("e:txt e:con -e:txt", SDEnglish + "|" + SFEnglish)]
    [DataRow("e:mkv -e:mp4", Episode10 + "|" + Episode2)]
    [DataRow("-e:txt -e:con -e:mkv -e:mp4 -e:jpg", NoExtension)]
    [DataRow("-e:txt -e:con -e:mkv -e:mp4 -e:jpg, e:jpg", NoExtension + "|" + Photo)]
    [DataRow("-e:txt -e:con -e:mkv -e:mp4 -e:jpg español", SDSpanish + "|" + SFSpanish)]
    public Task CombinesExtensions(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("100%", Done)]
    [DataRow("%", Done)]
    [DataRow("_", Done)]
    [DataRow("%_", Done)]
    [DataRow("[", Done)]
    [DataRow("[1]", Done)]
    [DataRow("done[1", Done)]
    [DataRow("100%_done[1] e:txt", Done)]
    [DataRow("-% -_ e:txt -rfile -afile -rdfile", SDRussian + "|" + SFRussian)]
    [DataRow("Русский", SDRussian + "|" + SFRussian)]
    [DataRow("español", SDSpanish + "|" + SFSpanish)]
    [DataRow("Español, Русский", SDSpanish + "|" + SFSpanish + "|" + SDRussian + "|" + SFRussian)]
    [DataRow("Русский -sf", SDRussian)]
    [DataRow("*\"" + TestLibrary.SpecialFolder + "\"", SFEnglish + "|" + SFSpanish + "|" + SFRussian)]
    [DataRow("*\"" + TestLibrary.SpecialFolder + "\" -e:txt -e:con", SFSpanish)]
    public Task MatchesWildcardAndUnicodeCharactersLiterally(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("*childdir", ChildAFile1 + "|" + ChildAFile2 + "|" + RepeatedAFile1 + "|" + RepeatedAFile2)]
    [DataRow("*childdir e:txt", ChildAFile1 + "|" + RepeatedAFile1)]
    [DataRow("*repeateddir -childdir", RDFile1 + "|" + RDFile2 + "|" + RepeatedRDFile1 + "|" + RepeatedRDFile2)]
    [DataRow("*rdfile", RDFile1 + "|" + RDFile2 + "|" + RepeatedRDFile1 + "|" + RepeatedRDFile2)]
    [DataRow("*.txt", TextFiles)]
    [DataRow("*.con, .mkv", SDEnglish + "|" + SFEnglish + "|" + Episode10 + "|" + Episode2)]
    [DataRow("*español", SDSpanish + "|" + SFSpanish)]
    [DataRow("*media t:vac", Photo + "|" + Holiday)]
    [DataRow("*media -t:vac -e:mkv", "")]
    [DataRow("*media -s:<1mb -w:>0", "")]
    [DataRow("*specialdir -e:txt -e:con", SDSpanish + "|" + SFSpanish)]
    [DataRow(
        "*media, childdir",
        MediaFiles + "|" + ChildAFile1 + "|" + ChildAFile2 + "|" + RepeatedAFile1 + "|" + RepeatedAFile2
    )]
    [DataRow("*media, childdir special:untagged", MediaFiles + "|" + ChildAFile2 + "|" + RepeatedAFile2)]
    public Task MatchesFullPathsWithEveryOtherTerm(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("e:mkv s:>250kb", Episode10)]
    [DataRow("e:mkv -s:>250kb", Episode2)]
    [DataRow("s:200kb", Episode2)]
    [DataRow("s:300kb", Episode10)]
    [DataRow("s:=10b e:txt", TextFiles)]
    [DataRow(
        "s:=10b -e:txt",
        ChildAFile2 + "|" + RepeatedAFile2 + "|" + SDEnglish + "|" + SDSpanish + "|" + SFEnglish + "|" + SFSpanish
    )]
    [DataRow("s:>10b", MediaFiles)]
    [DataRow("s:>10b, t:archived", MediaFiles + "|" + RFile2)]
    [DataRow("s:>=3kb s:<=3kb", Photo)]
    [DataRow("s:>1gb", "")]
    [DataRow("s:<0", "")]
    [DataRow("-s:<0", Visible)]
    [DataRow("s:>=0b -s:>=0b", "")]
    [DataRow("-s:=10b -s:>1mb", Episode10 + "|" + Episode2 + "|" + Photo)]
    [DataRow("-s:=10b -s:>1mb -e:mkv", Photo)]
    public Task CombinesSizes(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("w:>0 h:>0", Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow("w:>0, s:>250kb", Photo + "|" + Holiday + "|" + Episode2 + "|" + Episode10)]
    [DataRow("r:1280x720, r:1920x1080", Episode2 + "|" + Holiday)]
    [DataRow("w:>=1280 w:<=1920", Holiday + "|" + Episode2)]
    [DataRow("w:>=1280 -w:1920 w:<=1920", Episode2)]
    [DataRow("h:>=720 -e:mp4", Photo + "|" + Episode2)]
    [DataRow("*media -w:>0", Episode10)]
    [DataRow("-w:>0 *media", "")] // "*" past the start is a character, and no name has one
    [DataRow("w:=0", "")]
    [DataRow("h:0, w:<=0", "")]
    [DataRow("r:>=1280x720 s:<1mb", Photo + "|" + Episode2)]
    [DataRow("r:<=4032x3024 r:>=4032x3024", Photo)]
    [DataRow("-r:1280x720 -r:1920x1080 w:>0", Photo)]
    [DataRow("w:>1000 -h:>1000", Episode2)]
    [DataRow("r:>1000x700 -t:dog", Photo + "|" + Episode2)]
    [DataRow("w:>0 -t:animal", "")]
    public Task CombinesResolutions(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("PHOTO", Photo)]
    [DataRow("T:CAT E:JPG", Photo)]
    [DataRow("S:>1MB", Holiday)]
    [DataRow("W:>=1920 H:>=1080", Photo + "|" + Holiday)]
    [DataRow("R:1920X1080", Holiday)]
    [DataRow("*MEDIA -E:MKV", Photo + "|" + Holiday)]
    [DataRow("SPECIAL:UNTAGGED E:CON", SDEnglish + "|" + SFEnglish)]
    [DataRow("-T:ANIMAL -SPECIAL:UNTAGGED", Episode10 + "|" + ChildAFile1)]
    public Task PrefixesAndValuesIgnoreCase(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("\"episode 2\"", Episode2)]
    [DataRow("\"episode 2\", photo", Episode2 + "|" + Photo)]
    [DataRow("\"episode, photo\"", "")]
    [DataRow("-\"episode 1\" episode", Episode2)]
    [DataRow("\"episode\" \"2\"", Episode2)]
    [DataRow("t:\"science fiction\", t:dog", Episode10 + "|" + Episode2 + "|" + Holiday + "|" + RFile1)]
    [DataRow("t:\"science fiction\" \"episode 1\"", Episode10)]
    // A quote before the prefix makes the term a plain word.
    [DataRow("\"e:mkv\"", "")]
    [DataRow("\"t:cat\"", "")]
    [DataRow("\"-episode\"", "")]
    [DataRow("episode episode", Episode10 + "|" + Episode2)]
    [DataRow("e:mkv e:mkv", Episode10 + "|" + Episode2)]
    public Task QuotesAndRepeatedTerms(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    [DataRow("Media", "-e:mkv", Photo + "|" + Holiday)]
    [DataRow("Media", "e:mkv, t:vac", MediaFiles)]
    [DataRow("Media", "*media -episode", Photo + "|" + Holiday)]
    [DataRow("Media", "w:>0 -t:animal", "")]
    [DataRow(
        "RepeatedDir",
        "afile, rdfile1",
        RepeatedAFile1 + "|" + RepeatedAFile2 + "|" + RDFile1 + "|" + RepeatedRDFile1
    )]
    [DataRow("RepeatedDir/RepeatedDir", "rdfile -2", RepeatedRDFile1)]
    [DataRow("SpecialDir", "-e:txt", SDEnglish + "|" + SDSpanish + "|" + SFEnglish + "|" + SFSpanish)]
    [DataRow(Special, "e:con, e:txt", SFEnglish + "|" + SFRussian)]
    [DataRow("ChildDir", "special:untagged", ChildAFile2)]
    [DataRow("ChildDir", "t:cat", "")]
    [DataRow("ChildDir", "t:cat, t:favorite", ChildAFile1)]
    public Task EveryCombinationIsScopedToTheFolder(string path, string query, string expected) =>
        AssertFindsAsync(query, expected, path);

    [TestMethod]
    public async Task ExclusionsAreTheComplementOfAlternatives()
    {
        // De Morgan: "-a -b" finds exactly the visible files "a, b" doesn't.
        var visible = Visible.Split('|');
        string[] terms =
        [
            "episode",
            "afile",
            "e:mkv",
            "e:txt",
            "s:<1mb",
            "s:=10b",
            "w:>=1920",
            "h:<1080",
            "r:1920x1080",
            "t:animal",
            "t:vac",
            "special:untagged",
        ];
        foreach (var a in terms)
        {
            foreach (var b in terms)
            {
                var either = await SearchPathsAsync($"{a}, {b}");
                CollectionAssert.AreEquivalent(
                    visible.Except(either).ToArray(),
                    await SearchPathsAsync($"-{a} -{b}"),
                    $"“-{a} -{b}”"
                );
            }
        }
    }

    [TestMethod]
    public async Task ThreeTermsGiveTheIntersectionOfAllThree()
    {
        string[] terms =
        [
            "episode",
            "-afile",
            "e:mkv",
            "-e:txt",
            "s:<1mb",
            "-s:=10b",
            "w:>0",
            "-h:1080",
            "t:animal",
            "-t:vac",
            "special:untagged",
        ];
        var alone = new Dictionary<string, string[]>();
        foreach (var term in terms)
            alone[term] = await SearchPathsAsync(term);

        for (var i = 0; i < terms.Length; i++)
        {
            for (var j = i + 1; j < terms.Length; j++)
            {
                for (var k = j + 1; k < terms.Length; k++)
                {
                    var (a, b, c) = (terms[i], terms[j], terms[k]);
                    CollectionAssert.AreEquivalent(
                        alone[a].Intersect(alone[b]).Intersect(alone[c]).ToArray(),
                        await SearchPathsAsync($"{a} {b} {c}"),
                        $"“{a} {b} {c}”"
                    );
                    CollectionAssert.AreEquivalent(
                        alone[a].Union(alone[b].Intersect(alone[c])).ToArray(),
                        await SearchPathsAsync($"{a}, {b} {c}"),
                        $"“{a}, {b} {c}”"
                    );
                }
            }
        }
    }

    [TestMethod]
    [DataRow("e:txt, e:con, -s:<1kb")]
    [DataRow("-t:animal -e:txt")]
    [DataRow("*dir, w:>0")]
    [DataRow("-w:1920 -special:untagged, s:=10b e:con")]
    public async Task CombinedSearchesPageThroughEveryMatchInEverySort(string query)
    {
        var expected = await SearchPathsAsync(query);
        var search = _services.Get<FileSearchService>();
        foreach (var sort in Enum.GetValues<SortField>())
        {
            foreach (var descending in new[] { false, true })
            {
                var paths = new List<string>();
                string? after = null;
                int? total = null;
                do
                {
                    var page = (
                        await search.SearchAsync(
                            new SearchAsk
                            {
                                Query = query,
                                After = after,
                                Limit = 3,
                                Order = new(sort, descending),
                            },
                            TestContext.CancellationToken
                        )
                    )!;
                    total ??= page.Total;
                    paths.AddRange(page.Items.Select(i => i.Path));
                    after = page.HasMore ? page.Next : null;
                } while (after is not null);

                var label = $"“{query}” by {sort}{(descending ? " descending" : "")}";
                Assert.HasCount(expected.Length, paths, label);
                CollectionAssert.AreEquivalent(expected, paths, label);
                Assert.AreEqual(expected.Length, total, label);
            }
        }
    }
}
