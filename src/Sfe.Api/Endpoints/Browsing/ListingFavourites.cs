using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The signed-in account's favourites among the files of a listing or a search page
/// (agents/docs/features/favourites-and-ratings.md). Ratings come with the index's data, for everyone.
/// </summary>
internal static class ListingFavourites
{
    /// <summary>
    /// The items with the account's favourites, read in one query; as they are for visitors, accounts without
    /// <see cref="Rights.Favourites"/>, and when the index can't be read (logged: browsing works without it).
    /// </summary>
    public static async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        FavouriteService favourites,
        AccessState state,
        IReadOnlyList<LibraryItem> items,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        if (state.FavouritesAccount() is not { } user)
            return items;
        try
        {
            return await favourites.AttachAsync(user, items, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read the favourites of account {User}", user);
            return items;
        }
    }
}
