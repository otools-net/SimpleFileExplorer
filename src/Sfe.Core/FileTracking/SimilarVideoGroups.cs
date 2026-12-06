using Otools.Net.Sfe.Core.Trickplay;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// The groups of a comparison of <see cref="SimilarVideoFinder"/>, made from the fingerprints of the indexed videos
/// and kept until the next comparison.
/// </summary>
internal static class SimilarVideoGroups
{
    /// <summary>
    /// The groups of alike videos, most space to win back first (like the duplicates), then by the path of their
    /// first video.
    /// </summary>
    /// <param name="videos">The indexed videos.</param>
    /// <param name="fingerprints">One per video; null for those without.</param>
    /// <param name="minimumPercent">The least match, in percent, for videos to be grouped.</param>
    /// <param name="compared">Videos with a fingerprint.</param>
    /// <param name="cancellationToken">Stops the comparison.</param>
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

    /// <param name="group">The group, by the videos' places in their interval.</param>
    /// <param name="indexes">The videos of the group's interval, by their place in <paramref name="group"/>.</param>
    /// <param name="videos">The indexed videos.</param>
    /// <param name="fingerprints">One per video; null for those without.</param>
    private static StoredGroup ToStored(
        VideoGroup group,
        List<int> indexes,
        IReadOnlyList<(int Id, string FullName, long Size)> videos,
        VideoFingerprint?[] fingerprints
    )
    {
        List<StoredMember> members =
        [
            .. group.Members.Select(m =>
            {
                var i = indexes[m.Video];
                var fingerprint = fingerprints[i]!;
                return new StoredMember(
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
}
