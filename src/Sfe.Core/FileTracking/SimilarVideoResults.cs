namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Path">The folder asked for, relative to the library root.</param>
/// <param name="Status">The comparison running, or the last one.</param>
/// <param name="Summary">Totals of the last comparison; only on the first page, null before any comparison.</param>
/// <param name="Groups">The page's groups, most space to win back first.</param>
/// <param name="HasMore">More groups follow (<paramref name="Next"/>).</param>
/// <param name="Next">Value of the <c>after</c> parameter that requests the next page; null on the last page.</param>
/// <param name="TrickplayEnabled">Trickplay is made in the background: videos get the fingerprints compared
/// here.</param>
public sealed record SimilarVideoResults(
    string Path,
    SimilarVideoStatus Status,
    SimilarVideoSummary? Summary,
    IReadOnlyList<SimilarVideoGroup> Groups,
    bool HasMore,
    string? Next,
    bool TrickplayEnabled
);
