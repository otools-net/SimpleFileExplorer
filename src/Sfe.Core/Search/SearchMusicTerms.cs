using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using static Otools.Net.Sfe.Core.Search.SearchPredicateBuilder;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of the music tags terms (<see cref="MusicFilter"/>) on the library's files. A file whose tags don't
/// say (not an audio file, not read yet, nothing in the file) never matches a term, as unknown durations don't; its
/// negation finds it. A connection's files have no tags: none matches (<see cref="RemoteFile.MusicTag"/>).
/// </summary>
internal static class SearchMusicTerms
{
    public static Expression<Func<FileEntry, bool>> Of(MusicFilter filter)
    {
        // Each LIKE beside its column's "!= null": a NULL column must give false, not NULL, for "-artist:" to find it.
        var pattern = "%" + EscapeLike(filter.Text) + "%";
        return filter.Term switch
        {
            MusicTerm.Artist => f =>
                f.Artist != null && EF.Functions.Like(f.Artist, pattern, LikeEscape)
                || f.AlbumArtist != null && EF.Functions.Like(f.AlbumArtist, pattern, LikeEscape),
            MusicTerm.Album => f => f.Album != null && EF.Functions.Like(f.Album, pattern, LikeEscape),
            MusicTerm.Genre => f => f.Genre != null && EF.Functions.Like(f.Genre, pattern, LikeEscape),
            _ => Year(filter.FromYear, filter.ToYear),
        };
    }

    /// <summary>The year of release within the bounds, both included.</summary>
    private static Expression<Func<FileEntry, bool>> Year(int? from, int? to)
    {
        if (from is { } first && to is { } last)
            return f => f.ReleaseYear >= first && f.ReleaseYear <= last;
        if (from is { } after)
            return f => f.ReleaseYear >= after;
        var before = to!.Value;
        return f => f.ReleaseYear != null && f.ReleaseYear <= before;
    }
}
