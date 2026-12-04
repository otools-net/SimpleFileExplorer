using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Security.RightChecks;

/// <summary>Whose favourites and ratings a request reads (agents/docs/features/favourites-and-ratings.md).</summary>
internal static class MarkingAccounts
{
    /// <summary>
    /// The subject's account, whose favourites and ratings it sees and searches (<c>fav:</c>, <c>rating:</c>), when it
    /// has <see cref="Rights.Marks"/>; null for visitors and accounts without the right.
    /// </summary>
    public static int? MarkingAccount(this AccessState state) =>
        state is { User: { } user } && state.Has(Rights.Marks) ? user.Id : null;
}
