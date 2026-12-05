using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The searching account's favourites (<c>fav:</c>, its own only) and the files' ratings (<c>rating:</c>, the same for
/// everyone): negatable, combined with other terms.
/// </summary>
public sealed partial class SearchCombinationTests
{
    /// <summary>The account the fixture searches as.</summary>
    private const int Account = 7;

    /// <summary>Another account, whose favourites the searches never see.</summary>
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
    public Task FindsTheAccountsFavouritesAndTheRatings(string query, string expected) =>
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
    public async Task WithoutAnAccountThereAreNoFavouritesButTheRatingsAreThere()
    {
        var search = _services.Get<FileSearchService>();
        async Task<int> CountAsync(string query) =>
            (await search.SearchAsync(new SearchAsk { Query = query, Limit = 100 }, TestContext.CancellationToken))!
                .Items
                .Count;

        Assert.AreEqual(0, await CountAsync("fav:yes"));
        Assert.AreEqual(20, await CountAsync("fav:no"));
        Assert.AreEqual(3, await CountAsync("rating:>=1"), "One rating per file, for everyone");
        Assert.AreEqual(17, await CountAsync("rating:none"));
    }

    /// <summary>
    /// The searching account's favourites: photo.jpg, Holiday 2020.mp4, RFile1.txt; the other account's: Episode
    /// 10.mkv. The ratings, the same for both: photo.jpg 5 stars, Holiday 2020.mp4 3 stars, Episode 2.mkv 4 stars.
    /// </summary>
    private async Task MarkLibraryAsync()
    {
        var favourites = _services.Get<FavouriteService>();
        var ratings = _services.Get<RatingService>();
        async Task AddAsync(int account, params string[] paths)
        {
            var result = await favourites.SetAsync(
                account,
                new FavouriteChange(paths, true),
                TestContext.CancellationToken
            );
            Assert.IsNotNull(result.Files, string.Join("; ", result.Errors?.SelectMany(e => e.Value) ?? []));
        }
        async Task RateAsync(string path, int stars)
        {
            var result = await ratings.SetAsync(new RatingChange([path], stars), TestContext.CancellationToken);
            Assert.IsNotNull(result.Files, string.Join("; ", result.Errors?.SelectMany(e => e.Value) ?? []));
        }

        await AddAsync(Account, Photo, Holiday, RFile1);
        await AddAsync(OtherAccount, Episode10);
        await RateAsync(Photo, 5);
        await RateAsync(Holiday, 3);
        await RateAsync(Episode2, 4);
    }
}
