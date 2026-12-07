using Otools.Net.Sfe.Core.Collections;

namespace Otools.Net.Sfe.Tests.Collections;

/// <summary>
/// The places of a collection's items (<see cref="CollectionPositions"/>): a block put between two items takes numbers
/// in between and the others keep theirs, until the room runs out and everything is numbered again.
/// </summary>
[TestClass]
public sealed class CollectionPositionTests
{
    private const long Gap = CollectionPositions.Gap;

    private static readonly List<(int, long)> Three = [(1, Gap), (2, 2 * Gap), (3, 3 * Gap)];

    [TestMethod]
    public void FilesAddedToAnEmptyCollectionAreSpacedOut()
    {
        var placed = CollectionPositions.Place([], [7, 8], null);

        CollectionAssert.AreEqual(new long[] { Gap, 2 * Gap }, Order(placed, 7, 8));
    }

    [TestMethod]
    public void FilesAddedAtTheEndGoAfterTheLastOne()
    {
        var placed = CollectionPositions.Place(Three, [9], null);

        Assert.AreEqual(1, placed.Count, "The others keep their places");
        Assert.AreEqual(4 * Gap, placed[9]);
    }

    [TestMethod]
    public void ABlockPutBetweenTwoItemsTakesNumbersInBetween()
    {
        var placed = CollectionPositions.Place(Three, [8, 9], 2);

        Assert.AreEqual(2, placed.Count);
        Assert.IsTrue(Gap < placed[8] && placed[8] < placed[9] && placed[9] < 2 * Gap, "In order, between 1 and 2");
    }

    [TestMethod]
    public void ABlockPutFirstGoesBeforeTheFirstItem()
    {
        var placed = CollectionPositions.Place(Three, [3], 1);

        Assert.AreEqual(1, placed.Count);
        Assert.IsLessThan(Gap, placed[3]);
    }

    [TestMethod]
    public void MovedItemsLeaveTheirOldPlace()
    {
        // 1 moves before 3: between 2 and 3.
        var placed = CollectionPositions.Place(Three, [1], 3);

        Assert.IsTrue(2 * Gap < placed[1] && placed[1] < 3 * Gap);
    }

    [TestMethod]
    public void TheCollectionIsNumberedAgainOnlyWhenTheRoomRunsOut()
    {
        var items = new List<(int FileId, long Position)>(Three);
        var renumbered = 0;
        for (var file = 100; file < 160; file++)
        {
            // Always right before item 2: each time halves the room left there.
            var placed = CollectionPositions.Place(items, [file], 2);
            if (placed.Count > 1)
                renumbered++;
            items = [.. items.Where(i => !placed.ContainsKey(i.FileId)), .. placed.Select(p => (p.Key, p.Value))];
            items.Sort((a, b) => a.Position.CompareTo(b.Position));
        }

        Assert.AreEqual(2, renumbered, "About 24 blocks fit at one place before the room runs out");
        var order = items.Select(i => i.FileId).ToList();
        CollectionAssert.AreEqual(new[] { 1 }, order.Take(1).ToArray());
        CollectionAssert.AreEqual(new[] { 159, 2, 3 }, order.TakeLast(3).ToArray(), "The newest is closest to 2");
        Assert.AreEqual(items.Count, items.Select(i => i.Position).Distinct().Count(), "No two in one place");
    }

    private static long[] Order(Dictionary<int, long> placed, params int[] files) => [.. files.Select(f => placed[f])];
}
