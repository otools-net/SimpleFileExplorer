using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.Music;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The tags read from audio files (<c>artist:</c>, <c>album:</c>, <c>genre:</c>, <c>year:</c>): negatable, combined
/// with other terms, malformed ones ignored.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("artist:nina", RDFile2)]
    [DataRow("artist:\"miles davis\"", RepeatedRDFile1)]
    [DataRow("artist:various", RDFile2)]
    [DataRow("ARTIST:ac/dc", RDFile1)]
    [DataRow("artist:100%", "")]
    [DataRow("album:blue", RepeatedRDFile1)]
    [DataRow("album:\"back in\"", RDFile1)]
    [DataRow("genre:JAZZ", RDFile2 + "|" + RepeatedRDFile1)]
    [DataRow("year:1959", RDFile2 + "|" + RepeatedRDFile1)]
    [DataRow("year:=1980", RDFile1)]
    [DataRow("year:<1960", RDFile2 + "|" + RepeatedRDFile1)]
    [DataRow("year:<=1959", RDFile2 + "|" + RepeatedRDFile1)]
    [DataRow("year:1970..1989", RDFile1)]
    [DataRow("year:>=1980", RDFile1)]
    [DataRow("year:>1980", "")]
    [DataRow("genre:jazz -artist:nina", RepeatedRDFile1)]
    [DataRow("genre:jazz, artist:ac", RDFile1 + "|" + RDFile2 + "|" + RepeatedRDFile1)]
    [DataRow("rdfile1 year:<2000", RDFile1 + "|" + RepeatedRDFile1)]
    public Task FindsByTheMusicTags(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task MalformedMusicTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        foreach (
            var term in new[]
            {
                "artist:",
                "album:\"\"",
                "genre:",
                "year:soon",
                "year:1999..1990",
                "year:12345",
                "year:..1990",
                "year:>",
                "-genre:",
            }
        )
        {
            CollectionAssert.AreEquivalent(all, await SearchPathsAsync(term), $"“{term}” ignored, not a word");
        }
    }

    [TestMethod]
    public void ReadsTheYearsOfAYearTerm()
    {
        Assert.IsTrue(MusicFilterOf("year:<2000", out var before));
        Assert.AreEqual((null, 1999), (before.FromYear, before.ToYear));
        Assert.IsTrue(MusicFilterOf("year:>2000", out var after));
        Assert.AreEqual((2001, null), (after.FromYear, after.ToYear));
        Assert.IsTrue(MusicFilterOf("Year:1990..1999", out var decade));
        Assert.AreEqual((1990, 1999), (decade.FromYear, decade.ToYear));
        Assert.IsFalse(MusicFilterOf("title:x", out _));
    }

    private static bool MusicFilterOf(string token, out Core.Search.MusicFilter filter) =>
        Core.Search.MusicFilter.TryParse(token, out filter);

    /// <summary>
    /// RepeatedDir/RDFile1.txt: AC/DC, Back in Black, Hard Rock, 1980. RepeatedDir/RDFile2.txt: Nina Simone on
    /// Various Artists' Jazz Gold, Jazz, 1959. RepeatedDir/RepeatedDir/RDFile1.txt: Miles Davis, Kind of Blue, Jazz,
    /// 1959. Any file's row takes the columns; every other file: no tags.
    /// </summary>
    private async Task SetMusicTagsAsync()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        foreach (
            var (path, tags) in new (string, MusicTags)[]
            {
                (RDFile1, new("Back in Black", "AC/DC", null, "Back in Black", 6, null, 1980, "Hard Rock")),
                (RDFile2, new("Song", "Nina Simone", "Various Artists", "Jazz Gold", 2, 1, 1959, "Jazz")),
                (RepeatedRDFile1, new("So What", "Miles Davis", null, "Kind of Blue", 1, null, 1959, "Jazz")),
            }
        )
        {
            var fullName = _library.FullPath(path);
            Assert.AreEqual(
                1,
                await db
                    .Files.Where(f => f.FullName == fullName)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(f => f.TrackTitle, tags.Title)
                                .SetProperty(f => f.Artist, tags.Artist)
                                .SetProperty(f => f.AlbumArtist, tags.AlbumArtist)
                                .SetProperty(f => f.Album, tags.Album)
                                .SetProperty(f => f.TrackNumber, tags.Track)
                                .SetProperty(f => f.DiscNumber, tags.Disc)
                                .SetProperty(f => f.ReleaseYear, tags.Year)
                                .SetProperty(f => f.Genre, tags.Genre)
                                .SetProperty(f => f.MusicTagsVersion, MusicTagsReader.Version),
                        TestContext.CancellationToken
                    )
            );
        }
    }
}
