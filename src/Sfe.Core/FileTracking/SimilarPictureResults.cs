namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Path">The folder asked for, relative to the library root.</param>
/// <param name="Status">The comparison running, or the last one (the same status as the videos' comparison).</param>
/// <param name="Summary">Totals of the last comparison; only on the first page, null before any comparison.</param>
/// <param name="Groups">The page's groups, most space to win back first.</param>
/// <param name="HasMore">More groups follow (<paramref name="Next"/>).</param>
/// <param name="Next">Value of the <c>after</c> parameter that requests the next page; null on the last page.</param>
/// <param name="ThumbnailsAvailable">Thumbnails are on and ffmpeg is found: pictures get the hashes compared
/// here.</param>
/// <param name="CanRemove">
/// A picture can be removed in favour of one of its group (<c>POST /api/similar-pictures/remove</c>, turned on with
/// the duplicates' <c>FileTracking:Duplicates:AllowRemove</c>).
/// </param>
/// <param name="RemovesPermanently">A picture removed is deleted for good, not moved to the trash
/// (<c>Files:DeletePermanently</c>).</param>
public sealed record SimilarPictureResults(
    string Path,
    SimilarVideoStatus Status,
    SimilarPictureSummary? Summary,
    IReadOnlyList<SimilarPictureGroup> Groups,
    bool HasMore,
    string? Next,
    bool ThumbnailsAvailable,
    bool CanRemove,
    bool RemovesPermanently
);
