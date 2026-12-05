using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Security.RightChecks;

/// <summary>Whose favourites a request reads (agents/docs/features/favourites-and-ratings.md).</summary>
internal static class FavouriteAccounts
{
    /// <summary>
    /// The subject's account, whose favourites it sees and searches (<c>fav:</c>), when it has
    /// <see cref="Rights.Favourites"/>; null for visitors and accounts without the right.
    /// </summary>
    public static int? FavouritesAccount(this AccessState state) =>
        state is { User: { } user } && state.Has(Rights.Favourites) ? user.Id : null;
}
