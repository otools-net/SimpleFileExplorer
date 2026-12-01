using Otools.Net.Sfe.Core.Trickplay;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// The groups of a comparison of <see cref="SimilarVideoFinder"/>, made from the fingerprints of the indexed videos
/// and kept until the next comparison.
/// </summary>
internal static class SimilarVideoGroups
{
    /// <summary>A video of a group, as it was indexed when compared.</summary>
    /// <param name="Match">Percentage against the group's first video; null for that one.</param>
    /// <param name="Duration">Seconds of picture in its trickplay.</param>
    internal sealed record StoredVideo(int Id, string FullName, long Size, int? Match, int Duration);

    /// <param name="WastedBytes">What deleting all but the biggest video would win back.</param>
    internal sealed record StoredGroup(IReadOnlyList<StoredVideo> Videos, long WastedBytes);

    /// <summary>
    /// The groups of alike videos, most space to win back first (like the duplicates), then by the path of their
    /// first video.
    /// </summary>
    /// <param name="fingerprints">One per video; null for those without.</param>
    /// <param name="compared">Videos with a fingerprint.</param>
    public static List<StoredGroup> Find(
        IReadOnlyList<(int Id, string FullName, long Size)> videos,
        VideoFingerprint?[] fingerprints,
        int minimumPercent,
        out int compared,
        CancellationToken cancellationToken
    )
    {
        var groups = new List<StoredGroup>();
        compared = 0;
        // Frames of different intervals don't line up: only videos of one interval are compared.
        foreach (
            var interval in Enumerable
                .Range(0, videos.Count)
                .Where(i => fingerprints[i] is not null)
                .GroupBy(i => fingerprints[i]!.Interval)
        )
        {
            List<int> indexes = [.. interval];
            compared += indexes.Count;
            var found = VideoMatcher.FindGroups(
                [.. indexes.Select(i => fingerprints[i]!)],
                [.. indexes.Select(i => videos[i].Size)],
                minimumPercent,
                cancellationToken
            );
            foreach (var group in found)
                groups.Add(ToStored(group, indexes, videos, fingerprints));
        }

        groups.Sort(MostWastedFirst);
        return groups;
    }

    /// <summary>A group of these videos, with the bytes that all but the biggest take.</summary>
    public static StoredGroup Of(IReadOnlyList<StoredVideo> videos) =>
        new(videos, videos.Sum(v => v.Size) - videos.Max(v => v.Size));

    /// <param name="indexes">The videos of the group's interval, by their place in <paramref name="group"/>.</param>
    private static StoredGroup ToStored(
        VideoGroup group,
        List<int> indexes,
        IReadOnlyList<(int Id, string FullName, long Size)> videos,
        VideoFingerprint?[] fingerprints
    )
    {
        List<StoredVideo> members =
        [
            .. group.Members.Select(m =>
            {
                var i = indexes[m.Video];
                var fingerprint = fingerprints[i]!;
                return new StoredVideo(
                    videos[i].Id,
                    videos[i].FullName,
                    videos[i].Size,
                    m.Percent,
                    fingerprint.Count * fingerprint.Interval
                );
            }),
        ];
        return Of(members);
    }

    private static int MostWastedFirst(StoredGroup a, StoredGroup b) =>
        b.WastedBytes != a.WastedBytes
            ? b.WastedBytes.CompareTo(a.WastedBytes)
            : string.CompareOrdinal(a.Videos[0].FullName, b.Videos[0].FullName);
}
