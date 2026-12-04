using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The searching account's favourites and ratings (<c>fav:</c>, <c>rating:</c>): its own only, negatable, combined
/// with other terms.
/// </summary>
public sealed partial class SearchCombinationTests
{
    /// <summary>The account the fixture searches as.</summary>
    private const int Account = 7;

    /// <summary>Another account, whose marks the searches never see.</summary>
    private const int OtherAccount = 8;

    [TestMethod]
    [DataRow("fav:yes", Photo + "|" + Holiday + "|" + RFile1)]
    [DataRow("FAV:Yes", Photo + "|" + Holiday + "|" + RFile1)]
    [DataRow("-fav:no", Photo + "|" + Holiday + "|" + RFile1)]
    [DataRow("rating:4", Episode2)]
    [DataRow("rating:=4", Episode2)]
    [DataRow("rating:>=4", Photo + "|" + Episode2)]
    [DataRow("rating:>3", Photo + "|" + Episode2)]
    [DataRow("rating:<4", Holiday)]
    [DataRow("rating:<=1", "")]
    [DataRow("rating:>0", Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow("fav:yes rating:>=4", Photo)]
    [DataRow("fav:yes -rating:none", Photo + "|" + Holiday)]
    [DataRow("fav:yes e:txt, rating:4", RFile1 + "|" + Episode2)]
    [DataRow("fav:yes -t:dog", Photo)]
    public Task FindsTheAccountsFavouritesAndRatings(string query, string expected) =>
        AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task UnratedFilesAreRatingNoneAndMalformedTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        var unrated = await SearchPathsAsync("rating:none");
        var zero = await SearchPathsAsync("rating:0");
        var malformed = await SearchPathsAsync("fav:maybe rating:9");

        CollectionAssert.AreEquivalent(all.Except([Photo, Holiday, Episode2]).ToArray(), unrated);
        CollectionAssert.AreEquivalent(unrated, zero, "0 stars is no rating");
        CollectionAssert.AreEquivalent(all, malformed, "Ignored, not searched as words");
    }

    [TestMethod]
    public async Task WithoutAnAccountNothingIsMarked()
    {
        var search = _services.Get<FileSearchService>();
        async Task<int> CountAsync(string query) =>
            (await search.SearchAsync(new SearchAsk { Query = query, Limit = 100 }, TestContext.CancellationToken))!
                .Items
                .Count;

        Assert.AreEqual(0, await CountAsync("fav:yes"));
        Assert.AreEqual(0, await CountAsync("rating:>=1"));
        Assert.AreEqual(20, await CountAsync("rating:none"));
        Assert.AreEqual(20, await CountAsync("fav:no"));
    }

    /// <summary>
    /// The searching account: photo.jpg favourite and 5 stars, Holiday 2020.mp4 favourite and 3 stars, Episode 2.mkv 4
    /// stars, RFile1.txt favourite. The other account: Episode 10.mkv favourite and 5 stars, photo.jpg 1 star.
    /// </summary>
    private async Task MarkLibraryAsync()
    {
        var marks = _services.Get<FileMarkService>();
        async Task MarkAsync(int account, string path, bool? favourite, int? rating)
        {
            var result = await marks.SetAsync(
                account,
                new FileMarkChange([path], favourite, rating),
                TestContext.CancellationToken
            );
            Assert.IsNotNull(result.Files, string.Join("; ", result.Errors?.SelectMany(e => e.Value) ?? []));
        }

        await MarkAsync(Account, Photo, true, 5);
        await MarkAsync(Account, Holiday, true, 3);
        await MarkAsync(Account, Episode2, null, 4);
        await MarkAsync(Account, RFile1, true, null);
        await MarkAsync(OtherAccount, Episode10, true, 5);
        await MarkAsync(OtherAccount, Photo, false, 1);
    }
}
