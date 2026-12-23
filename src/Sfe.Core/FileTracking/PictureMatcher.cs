using System.Numerics;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Groups pictures whose hashes (<see cref="PictureHash"/>) are at most a few bits apart, without comparing every pair.
/// </summary>
/// <remarks>
/// <para>
/// Multi-index hashing: the 64 bits are cut in <see cref="BandCount"/> bands of 16. Two hashes at most <c>d</c> bits
/// apart differ in some band by at most <c>d / 4</c> bits (if every band differed by more, they would differ by more
/// than <c>d</c>). So, band after band, the pictures are sorted by that band's value (a counting sort: one bucket per
/// value), and each bucket is compared only with itself and the buckets whose value is within <c>d / 4</c> bits of
/// its own (1, 17 or 137 buckets for 0, 1 or 2 bits). Every pair within <c>d</c> bits is met in at least one band:
/// the result is what comparing every pair would give, at a cost that grows with the pictures sharing band values.
/// </para>
/// <para>
/// Memory: the hashes, one int per picture for the union-find and one for the band being sorted, and a table of 65,536
/// bucket starts. A bucket of more than <see cref="BucketLimit"/> pictures (a band value most pictures share) is
/// passed: comparing it would cost its square, and pictures matching there almost always meet in another band too.
/// </para>
/// </remarks>
internal static class PictureMatcher
{
    /// <summary>Bands the hashes are cut in.</summary>
    public const int BandCount = 4;

    /// <summary>A bucket holding more pictures than this is passed.</summary>
    public const int BucketLimit = 4096;

    private const int BandBits = PictureHash.Bits / BandCount;
    private const int Buckets = 1 << BandBits;

    /// <summary>
    /// The groups of pictures linked by hashes at most <paramref name="maxDistance"/> bits apart (a picture matching
    /// any of a group is in it), as indexes into <paramref name="hashes"/>; groups of two or more only.
    /// </summary>
    /// <param name="hashes">The pictures' hashes.</param>
    /// <param name="maxDistance">The most bits two hashes may differ by, at most 11 (2 bits per band).</param>
    /// <param name="cancellationToken">Stops the comparison.</param>
    public static List<List<int>> FindGroups(long[] hashes, int maxDistance, CancellationToken cancellationToken)
    {
        var links = new Links(hashes, maxDistance);
        var masks = Masks(maxDistance / BandCount);
        for (var band = 0; band < BandCount; band++)
            LinkBand(links, band, masks, cancellationToken);
        return links.Groups();
    }

    /// <summary>
    /// The bucket values within <paramref name="radius"/> bits of 0: XORed with a value, its neighbours.
    /// </summary>
    internal static int[] Masks(int radius) =>
        [.. Enumerable.Range(0, Buckets).Where(m => BitOperations.PopCount((uint)m) <= radius)];

    /// <summary>Links the pictures whose hashes are close and whose values in <paramref name="band"/> are.</summary>
    private static void LinkBand(Links links, int band, int[] masks, CancellationToken cancellationToken)
    {
        var (starts, order) = SortByBand(links.Hashes, band);
        for (var value = 0; value < Buckets; value++)
        {
            if ((value & 0xFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();
            var bucket = order.AsSpan(starts[value], starts[value + 1] - starts[value]);
            if (bucket.IsEmpty || bucket.Length > BucketLimit)
                continue;
            foreach (var mask in masks)
            {
                // Each pair of buckets once: from the lower value.
                var other = value ^ mask;
                if (mask == 0)
                    links.Within(bucket);
                else if (other > value && starts[other + 1] - starts[other] is > 0 and <= BucketLimit)
                    links.Across(bucket, order.AsSpan(starts[other], starts[other + 1] - starts[other]));
            }
        }
    }

    /// <summary>
    /// A counting sort of the pictures by their value in <paramref name="band"/>: the pictures of value <c>v</c> are
    /// <c>order[starts[v]..starts[v + 1]]</c>.
    /// </summary>
    private static (int[] Starts, int[] Order) SortByBand(long[] hashes, int band)
    {
        var starts = new int[Buckets + 1];
        for (var i = 0; i < hashes.Length; i++)
            starts[BandValue(hashes[i], band) + 1]++;
        for (var v = 0; v < Buckets; v++)
            starts[v + 1] += starts[v];
        var next = starts[..Buckets];
        var order = new int[hashes.Length];
        for (var i = 0; i < hashes.Length; i++)
            order[next[BandValue(hashes[i], band)]++] = i;
        return (starts, order);
    }

    private static int BandValue(long hash, int band) => (int)((ulong)hash >> (band * BandBits)) & (Buckets - 1);

    /// <summary>The pictures linked so far: a union-find over their indexes.</summary>
    private sealed class Links(long[] hashes, int maxDistance)
    {
        private readonly int[] _parents = [.. Enumerable.Range(0, hashes.Length)];

        public long[] Hashes { get; } = hashes;

        public void Within(ReadOnlySpan<int> bucket)
        {
            for (var x = 0; x < bucket.Length; x++)
            {
                for (var y = x + 1; y < bucket.Length; y++)
                    LinkWhenClose(bucket[x], bucket[y]);
            }
        }

        public void Across(ReadOnlySpan<int> bucket, ReadOnlySpan<int> other)
        {
            foreach (var a in bucket)
            {
                foreach (var b in other)
                    LinkWhenClose(a, b);
            }
        }

        private void LinkWhenClose(int a, int b)
        {
            if (PictureHash.Distance(Hashes[a], Hashes[b]) <= maxDistance)
                _parents[Find(a)] = Find(b);
        }

        private int Find(int v)
        {
            while (_parents[v] != v)
                v = _parents[v] = _parents[_parents[v]];
            return v;
        }

        /// <summary>The groups of two or more, each by increasing index.</summary>
        public List<List<int>> Groups()
        {
            var sizes = new int[_parents.Length];
            for (var i = 0; i < _parents.Length; i++)
                sizes[Find(i)]++;
            var byRoot = new Dictionary<int, List<int>>();
            for (var i = 0; i < _parents.Length; i++)
            {
                var root = Find(i);
                if (sizes[root] < 2)
                    continue;
                if (!byRoot.TryGetValue(root, out var members))
                    byRoot[root] = members = [];
                members.Add(i);
            }

            return [.. byRoot.Values];
        }
    }
}
