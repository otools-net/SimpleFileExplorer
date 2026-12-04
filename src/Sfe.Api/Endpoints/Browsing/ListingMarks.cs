using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// The signed-in account's favourites and ratings on the files of a listing or a search page
/// (agents/docs/features/favourites-and-ratings.md).
/// </summary>
internal static class ListingMarks
{
    /// <summary>
    /// The items with the account's marks, read in one query; as they are for visitors, accounts without
    /// <see cref="Rights.Marks"/>, and when the index can't be read (logged: browsing works without it).
    /// </summary>
    public static async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        FileMarkService marks,
        AccessState state,
        IReadOnlyList<LibraryItem> items,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        if (state.MarkingAccount() is not { } user)
            return items;
        try
        {
            return await marks.AttachAsync(user, items, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read the favourites and ratings of account {User}", user);
            return items;
        }
    }
}
