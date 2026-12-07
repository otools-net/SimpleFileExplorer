namespace Otools.Net.Sfe.Core.Collections;

/// <summary>
/// Where the items of a collection stand (<see cref="Data.CollectionItem.Position"/>): whole numbers spaced
/// <see cref="Gap"/> apart, so that a block of items put between two others takes numbers in between and the rest
/// keep theirs. Only when the room between two items runs out (about 24 blocks put at the same place, each halving
/// it) is the whole collection numbered again, which its cap (<see cref="CollectionLimits.MaxItems"/>) keeps small.
/// Whole numbers rather than fractions written as text: they sort the same on every database (no collation), and a
/// position is one 8-byte column.
/// </summary>
public static class CollectionPositions
{
    /// <summary>The room left between two items numbered afresh.</summary>
    public const long Gap = 1L << 24;

    /// <summary>
    /// The new positions after putting <paramref name="block"/> (files, in the order they should have) before the
    /// file <paramref name="before"/>, or at the end when it is null or not among <paramref name="current"/>.
    /// <paramref name="current"/> is every item of the collection, in order; files of the block may be among them
    /// (they move) or not (they are added).
    /// </summary>
    /// <returns>
    /// The position of each file that changes: the block's, or every file's when they were numbered again.
    /// </returns>
    public static Dictionary<int, long> Place(
        IReadOnlyList<(int FileId, long Position)> current,
        IReadOnlyList<int> block,
        int? before
    )
    {
        var moving = block.ToHashSet();
        var others = current.Where(item => !moving.Contains(item.FileId)).ToList();
        var at = before is { } id ? others.FindIndex(item => item.FileId == id) : -1;
        if (at < 0)
            at = others.Count;
        var count = block.Count;
        long lower,
            upper;
        if (others.Count == 0)
            (lower, upper) = (0, Gap * (count + 1));
        else if (at == others.Count)
            (lower, upper) = (others[^1].Position, others[^1].Position + Gap * (count + 1));
        else if (at == 0)
            (lower, upper) = (others[0].Position - Gap * (count + 1), others[0].Position);
        else
            (lower, upper) = (others[at - 1].Position, others[at].Position);

        var step = (upper - lower) / (count + 1);
        if (step >= 1)
            return block.Select((fileId, i) => (fileId, lower + step * (i + 1))).ToDictionary();

        // No room left there: everything numbered again, in the new order.
        var order = others.Select(item => item.FileId).ToList();
        order.InsertRange(at, block);
        return order.Select((fileId, i) => (fileId, Gap * (i + 1))).ToDictionary();
    }
}
