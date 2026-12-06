using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;

namespace Otools.Net.Sfe.Tests.Duplicates;

/// <summary>
/// <see cref="PictureMatcher"/>'s groups are those of comparing every pair (on sets small enough for that), and the
/// percentages and distances of <see cref="PictureHash"/> agree.
/// </summary>
[TestClass]
public sealed class PictureMatcherTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(6)]
    [DataRow(8)]
    [DataRow(10)]
    [DataRow(11)]
    public void GroupsAreThoseOfComparingEveryPair(int maxDistance)
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var hashes = NearDuplicates(new Random(seed * 31 + maxDistance), 600);

            var found = PictureMatcher.FindGroups(hashes, maxDistance, TestContext.CancellationToken);

            CollectionAssert.AreEquivalent(BruteForce(hashes, maxDistance), found.Select(Key).ToList(), $"seed {seed}");
        }
    }

    [TestMethod]
    public void FarPicturesStayApartAndEqualOnesGroup()
    {
        long[] hashes =
        [
            0x0F0F_0F0F_0F0F_0F0FL,
            0x0F0F_0F0F_0F0F_0F0FL,
            ~0x0F0F_0F0F_0F0F_0F0FL,
            0x1234_5678_9ABC_DEF0L,
        ];

        var found = PictureMatcher.FindGroups(hashes, 6, TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { 0, 1 }, Assert.ContainsSingle(found));
    }

    [TestMethod]
    public void AGroupFollowsItsLinks()
    {
        // 0 and 2 are 8 bits apart, each 4 from 1: one group, as the similar videos' groups are made.
        long[] hashes = [0L, 0xFL, 0xFFL];

        var found = PictureMatcher.FindGroups(hashes, 4, TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Assert.ContainsSingle(found));
    }

    [TestMethod]
    public void ABucketOverTheLimitIsPassed()
    {
        // Every hash shares all four band values with the others: each bucket is too big to compare.
        var hashes = Enumerable.Repeat(0x0123_4567_89AB_CDEFL, PictureMatcher.BucketLimit + 1).ToArray();

        Assert.IsEmpty(PictureMatcher.FindGroups(hashes, 0, TestContext.CancellationToken));
    }

    [TestMethod]
    public void NeighbourBucketsAreThoseWithinTheBandRadius()
    {
        Assert.HasCount(1, PictureMatcher.Masks(0));
        Assert.HasCount(17, PictureMatcher.Masks(1));
        Assert.HasCount(137, PictureMatcher.Masks(2));
    }

    [TestMethod]
    public void PercentagesAndDistancesAgree()
    {
        for (var percent = SimilarPictureFinder.LowestMinimumPercent; percent <= 100; percent++)
        {
            var most = PictureHash.MaxDistance(percent);
            Assert.IsGreaterThanOrEqualTo(percent, PictureHash.Similarity(most), $"{percent} %");
            Assert.IsLessThan(percent, PictureHash.Similarity(most + 1), $"{percent} %");
        }

        Assert.AreEqual(6, PictureHash.MaxDistance(90));
        Assert.AreEqual(10, PictureHash.MaxDistance(SimilarPictureFinder.LowestMinimumPercent));
        Assert.AreEqual(100, PictureHash.Similarity(0));
        Assert.AreEqual(64, PictureHash.Distance(0L, -1L));
    }

    [TestMethod]
    public void AHundredThousandPicturesAreComparedQuickly()
    {
        var hashes = NearDuplicates(new Random(7), 100_000);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var found = PictureMatcher.FindGroups(hashes, 10, TestContext.CancellationToken);

        Assert.IsNotEmpty(found);
        // Comparing every pair would be 5 billion comparisons; the bands make it a fraction of a second.
        Assert.IsLessThan(TimeSpan.FromSeconds(20), clock.Elapsed);
    }

    /// <summary>Random hashes, a third of them copies of an earlier one with up to 12 bits changed.</summary>
    private static long[] NearDuplicates(Random random, int count)
    {
        var hashes = new long[count];
        for (var i = 0; i < count; i++)
        {
            if (i == 0 || random.Next(3) != 0)
            {
                hashes[i] = random.NextInt64(long.MinValue, long.MaxValue);
                continue;
            }

            var hash = hashes[random.Next(i)];
            for (var flips = random.Next(13); flips > 0; flips--)
                hash ^= 1L << random.Next(64);
            hashes[i] = hash;
        }

        return hashes;
    }

    private static List<string> BruteForce(long[] hashes, int maxDistance)
    {
        var parents = Enumerable.Range(0, hashes.Length).ToArray();
        int Find(int v) => parents[v] == v ? v : parents[v] = Find(parents[v]);
        for (var a = 0; a < hashes.Length; a++)
        {
            for (var b = a + 1; b < hashes.Length; b++)
            {
                if (PictureHash.Distance(hashes[a], hashes[b]) <= maxDistance)
                    parents[Find(a)] = Find(b);
            }
        }

        return
        [
            .. Enumerable
                .Range(0, hashes.Length)
                .GroupBy(Find)
                .Where(g => g.Count() > 1)
                .Select(g => Key([.. g.Order()])),
        ];
    }

    private static string Key(List<int> group) => string.Join(",", group);
}
