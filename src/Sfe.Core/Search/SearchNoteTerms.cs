using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using static Otools.Net.Sfe.Core.Search.SearchPredicateBuilder;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The predicates of the <c>desc:</c> terms (<see cref="NoteFilter"/>) on the library's files
/// (agents/docs/features/descriptions.md). The description is joined by the file's key (one row at most per file); the
/// text is matched with a LIKE, which no index helps, as words in names are: the search pages by key and stops at a
/// page's worth of matches, and the database can start from the notes, few next to the files.
/// </summary>
internal static class SearchNoteTerms
{
    public static Expression<Func<FileEntry, bool>> Of(NoteFilter filter)
    {
        if (!filter.Described)
            return f => f.Note == null;
        if (filter.Text is not { } text)
            return f => f.Note != null;
        var pattern = "%" + EscapeLike(text) + "%";
        return f => f.Note != null && EF.Functions.Like(f.Note.Text, pattern, LikeEscape);
    }
}
