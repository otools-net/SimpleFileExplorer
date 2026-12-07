using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Connections.Sharing;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Connections.Indexing.IndexListings;

/// <summary>
/// What folder rules leave out of an index listing, as conditions on its rows: the hidden children by key, or all
/// but the children a folder only leads to; the items a rule set elsewhere hides, by their provider's id. And the
/// name filter: the rows whose name contains its text, compared as the search compares names (a <c>LIKE</c>, which
/// ignores case on every database; accents too on SQL Server, under an accent-insensitive collation).
/// </summary>
/// <remarks>
/// Names become keys as the index makes them (<see cref="RemoteIndexKeys.Key"/>). The route still checks each item
/// shown by its path and id (<see cref="ConnectionFolders.Seen"/>): a name the rules and the key fold apart is never
/// shown, whatever this filter missed.
/// </remarks>
internal sealed class IndexListingFilter
{
    private readonly List<string>? _only;
    private readonly List<string> _hidden;
    private readonly List<string> _hiddenIds;
    private readonly string? _namePattern;
    private readonly bool _foldAccents;

    /// <param name="asked">The listing asked, with folder rules' filter and the name filter.</param>
    /// <param name="folderKey">The folder's key.</param>
    /// <param name="foldAccents">The database is SQL Server, where a collation makes the name filter ignore
    /// accents.</param>
    public IndexListingFilter(IndexListingQuery asked, string folderKey, bool foldAccents = false)
    {
        var caseInsensitive = asked.Target.CaseInsensitive;
        string KeyOf(string name) => RemotePaths.Combine(folderKey, RemoteIndexKeys.Key(name, caseInsensitive));
        _only = asked.Filter?.Only?.Select(KeyOf).Distinct().ToList();
        _hidden = asked.Filter?.Hidden.Select(KeyOf).Distinct().ToList() ?? [];
        _hiddenIds = [.. asked.HiddenIds];
        if (asked.Query.Names is { } names)
            _namePattern = "%" + SearchPredicateBuilder.EscapeLike(names.Text) + "%";
        _foldAccents = foldAccents;
    }

    /// <summary>What it leaves out, as a text: a later page goes on by key only for the same filter.</summary>
    public string Signature =>
        string.Join('\n', [.. (_only ?? []).Select(k => "o" + k), .. _hidden.Select(k => "h" + k), .. _hiddenIds]);

    public IQueryable<IndexListingRow> Apply(IQueryable<IndexListingRow> rows)
    {
        if (_only is { } only)
            rows = rows.Where(r => only.Contains(r.FullName));
        if (_hidden.Count > 0)
        {
            var hidden = _hidden;
            rows = rows.Where(r => !hidden.Contains(r.FullName));
        }
        if (_hiddenIds.Count > 0)
        {
            var ids = _hiddenIds;
            rows = rows.Where(r => r.ProviderId == null || !ids.Contains(r.ProviderId));
        }
        return _namePattern is { } pattern ? Named(rows, pattern) : rows;
    }

    private IQueryable<IndexListingRow> Named(IQueryable<IndexListingRow> rows, string pattern) =>
        _foldAccents
            ? rows.Where(r =>
                EF.Functions.Like(
                    EF.Functions.Collate(r.Name, AccentInsensitive),
                    pattern,
                    SearchPredicateBuilder.LikeEscape
                )
            )
            : rows.Where(r => EF.Functions.Like(r.Name, pattern, SearchPredicateBuilder.LikeEscape));

    /// <summary>SQL Server's collation that ignores case and accents.</summary>
    private const string AccentInsensitive = "Latin1_General_100_CI_AI";
}
