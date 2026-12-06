using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>
/// The files an account started and didn't finish, the latest first: videos, audio files, PDFs and books (the
/// dashboard's Continue card, agents/docs/features/watched-and-resume.md). One query on the account's rows by
/// <see cref="PlaybackState.UpdatedAt"/> (the index (UserId, UpdatedAt)), joined to the files it may see.
/// </summary>
public sealed class ContinueList(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    FileSearchService search
)
{
    /// <summary>The most files the list may give.</summary>
    public const int MaxCount = 50;

    /// <summary>
    /// The first <paramref name="count"/> files <paramref name="userId"/> started and didn't finish among those
    /// <paramref name="visible"/> keeps (null: all), latest first, with their tags (not their playback: the caller
    /// attaches it with the favourites).
    /// </summary>
    public async Task<List<LibraryItem>> ReadAsync(
        int userId,
        PathFilter? visible,
        int count,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var files = db.Files.AsNoTracking().WhereVisible(db, visible, f => f.FullName, paths);
        var started =
            from state in db.PlaybackStates
            where state.UserId == userId && !state.Finished
            join file in files on state.FileId equals file.Id
            orderby state.UpdatedAt descending, state.FileId descending
            select file;
        return await search.ItemsAsync(started, Math.Clamp(count, 1, MaxCount), graph, cancellationToken);
    }
}
