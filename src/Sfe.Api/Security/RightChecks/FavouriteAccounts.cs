using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Security.RightChecks;

/// <summary>
/// Whose favourites (agents/docs/features/favourites-and-ratings.md) and playback
/// (agents/docs/features/watched-and-resume.md) a request reads.
/// </summary>
internal static class FavouriteAccounts
{
    /// <summary>
    /// The subject's account, whose favourites it sees and searches (<c>fav:</c>), when it has
    /// <see cref="Rights.Favourites"/>; null for visitors and accounts without the right.
    /// </summary>
    public static int? FavouritesAccount(this AccessState state) =>
        state is { User: { } user } && state.Has(Rights.Favourites) ? user.Id : null;

    /// <summary>
    /// The subject's account, whose playback it sees and searches (<c>watched:</c>), when it has
    /// <see cref="Rights.Playback"/>; null for visitors and accounts without the right.
    /// </summary>
    public static int? PlaybackAccount(this AccessState state) =>
        state is { User: { } user } && state.Has(Rights.Playback) ? user.Id : null;
}
