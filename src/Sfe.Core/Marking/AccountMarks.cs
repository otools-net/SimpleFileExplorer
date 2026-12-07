using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// What each account keeps for itself on the library's files and listings show it: its favourites and how far it
/// played each file; and, for everyone, which files have a description. A page of items gets each in one query.
/// </summary>
public sealed class AccountMarks(FavouriteService favourites, PlaybackService playback, Notes.FileNoteService notes)
{
    /// <summary>
    /// The items with the favourites of <paramref name="favouritesOf"/> and the playback of
    /// <paramref name="playbackOf"/>; null leaves that part out (no account, or no right to it). The files with a
    /// description are marked whatever the account.
    /// </summary>
    public async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        int? favouritesOf,
        int? playbackOf,
        IReadOnlyList<LibraryItem> items,
        CancellationToken cancellationToken = default
    )
    {
        items = await notes.AttachAsync(items, cancellationToken);
        if (favouritesOf is { } favouriteUser)
            items = await favourites.AttachAsync(favouriteUser, items, cancellationToken);
        if (playbackOf is { } playbackUser)
            items = await playback.AttachAsync(playbackUser, items, cancellationToken);
        return items;
    }
}
