using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The signed-in account's own marks on the files of a listing or a search page: its favourites
/// (agents/docs/features/favourites-and-ratings.md) and how far it played them
/// (agents/docs/features/watched-and-resume.md); and, for everyone, which files have a description
/// (agents/docs/features/descriptions.md). Ratings come with the index's data, for everyone.
/// </summary>
internal static class ListingMarks
{
    /// <summary>
    /// The items with their descriptions marked and the account's favourites and playback, each read in one query
    /// (the account's when it has their right); as they are when the index can't be read (logged: browsing works
    /// without them).
    /// </summary>
    public static async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        AccountMarks marks,
        AccessState state,
        IReadOnlyList<LibraryItem> items,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        var (favourites, playback) = (state.FavouritesAccount(), state.PlaybackAccount());
        try
        {
            return await marks.AttachAsync(favourites, playback, items, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read the marks of account {User}", favourites ?? playback);
            return items;
        }
    }
}
