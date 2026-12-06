using Otools.Net.Sfe.Core.Access.FolderPolicies;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>The pages of the last comparison's groups (see <see cref="SimilarVideoFinder"/>).</summary>
public sealed partial class SimilarVideoFinder
{
    /// <param name="relativeDirectory">Only groups with a video in this folder (or below) are listed; empty for
    /// all.</param>
    /// <param name="after"><see cref="SimilarVideoResults.Next"/> of the previous page; null for the first one.</param>
    /// <param name="limit">Groups per page; null for the default.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): the other videos are left out of the groups, and groups with
    /// fewer than two left out of the list; null = everywhere.
    /// </param>
    /// <returns>null when <paramref name="relativeDirectory"/> is invalid, or <paramref name="after"/> is not a page of
    /// the last comparison.</returns>
    public async Task<SimilarVideoResults?> FindAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (await PageAsync(relativeDirectory, after, limit, visible, cancellationToken) is not { } page)
            return null;
        var trickplayEnabled = Services.Options.CurrentValue.Trickplay.Enabled;
        if (page is not { Snapshot: { } snapshot, Shown: { } shown })
            return new SimilarVideoResults(page.Path, page.Status, null, [], false, null, trickplayEnabled);

        return new SimilarVideoResults(
            Path: page.Path,
            Status: page.Status,
            Summary: page.IsFirst ? Summarize(shown, snapshot) : null,
            Groups:
            [
                .. page.Groups.Select(g => new SimilarVideoGroup(
                    g.Stored.Members.Count,
                    g.Stored.WastedBytes,
                    [.. g.Members.Select(m => new SimilarVideo(m.Item, m.Stored.Match, m.Stored.Duration))]
                )),
            ],
            HasMore: page.Next is not null,
            Next: page.Next,
            TrickplayEnabled: trickplayEnabled
        );
    }

    private static SimilarVideoSummary Summarize(IReadOnlyList<StoredGroup> groups, Snapshot snapshot) =>
        new(
            groups.Count,
            groups.Sum(g => g.Members.Count),
            groups.Sum(g => g.WastedBytes),
            snapshot.Files,
            snapshot.Compared,
            snapshot.MinimumPercent
        );
}
