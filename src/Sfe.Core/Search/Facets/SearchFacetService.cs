using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search.Suggestions;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Search.Facets;

/// <summary>
/// Counts the files of a search by kind, extension, year taken and tag, on demand (the filter panel's "Show counts").
/// The matches are counted first, up to <see cref="MaxFiles"/> + 1 as the search's own count does: above that nothing
/// else is read, so the work stays that of one bounded search, never of the whole index. Everything stops at
/// <see cref="Timeout"/>.
/// </summary>
public sealed class SearchFacetService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    FileSearchService search,
    MediaClassifier classifier
)
{
    /// <summary>The most files a search may find for its files to be counted by value, by default.</summary>
    public const int DefaultMaxFiles = 10_000;

    /// <summary>The most values listed for extensions, years and tags.</summary>
    public const int MaxValues = 10;

    /// <summary>How long the counts may take, by default.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private static readonly (ItemKind Kind, string Name)[] KindNames =
    [
        (ItemKind.Image, "image"),
        (ItemKind.Video, "video"),
        (ItemKind.Audio, "audio"),
        (ItemKind.File, "other"),
    ];

    /// <summary>The most files a search may find for its files to be counted by value.</summary>
    public int MaxFiles { get; init; } = DefaultMaxFiles;

    /// <summary>How long the counts may take: then none is given (<see cref="SearchFacets.TimedOut"/>).</summary>
    public TimeSpan Timeout { get; init; } = DefaultTimeout;

    /// <summary>
    /// The counts of the files <paramref name="ask"/> finds (its query, folder, folder rules, account).
    /// </summary>
    /// <returns>null when <see cref="SearchAsk.Folder"/> is not a folder of the library.</returns>
    public async Task<SearchFacets?> CountAsync(SearchAsk ask, CancellationToken cancellationToken = default)
    {
        if (!paths.TryResolve(ask.Folder, out var directory))
            return null;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // CancelAfter(Zero) only starts a timer, which a quick count can beat: no time is no time at all.
        if (Timeout <= TimeSpan.Zero)
            await limit.CancelAsync();
        else
            limit.CancelAfter(Timeout);
        try
        {
            return await CountAsync(ask, directory, limit.Token);
        }
        catch (Exception ex) when (OutOfTime(ex, limit, cancellationToken))
        {
            return None(0) with { TimedOut = true };
        }
    }

    private static bool OutOfTime(Exception ex, CancellationTokenSource limit, CancellationToken caller) =>
        ex is OperationCanceledException or DbException
        && limit.IsCancellationRequested
        && !caller.IsCancellationRequested;

    private static SearchFacets None(int total) => new(total, false, false, [], [], [], []);

    private async Task<SearchFacets> CountAsync(SearchAsk ask, string directory, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var files = search
            .Matches(db, graph, ask.Query, directory, ask.Accounts)
            .WhereVisible(db, ask.Visible, f => f.FullName, paths);
        var total = await files.Take(MaxFiles + 1).CountAsync(cancellationToken);
        if (total > MaxFiles)
            return None(total) with { TooMany = true };

        var extensions = await files
            .GroupBy(f => f.Extension)
            .Select(g => new { Extension = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var byExtension = extensions
            .Select(e => (Name: e.Extension.TrimStart('.').ToLowerInvariant(), e.Count))
            .GroupBy(e => e.Name)
            .Select(g => (g.Key, Count: g.Sum(e => e.Count)))
            .ToList();
        return None(total) with
        {
            Kinds = Kinds(byExtension),
            Extensions = Most(byExtension.Where(e => e.Key.Length > 0), e => $"{SearchQuery.ExtensionPrefix}{e}"),
            Years = await YearsAsync(files, cancellationToken),
            Tags = await TagsAsync(files, graph, cancellationToken),
        };
    }

    /// <summary>Every kind found, in the order of <c>type:</c>'s help.</summary>
    private List<FacetCount> Kinds(List<(string Key, int Count)> byExtension)
    {
        var counts = byExtension
            .GroupBy(e => classifier.Classify(e.Key))
            .ToDictionary(g => g.Key, g => g.Sum(e => e.Count));
        return
        [
            .. KindNames
                .Where(k => counts.ContainsKey(k.Kind))
                .Select(k => new FacetCount(k.Name, SearchQuery.TypePrefix + k.Name, counts[k.Kind])),
        ];
    }

    private static List<FacetCount> Most(IEnumerable<(string Key, int Count)> values, Func<string, string> term) =>
        [
            .. values
                .OrderByDescending(v => v.Count)
                .ThenBy(v => v.Key, StringComparer.Ordinal)
                .Take(MaxValues)
                .Select(v => new FacetCount(v.Key, term(v.Key), v.Count)),
        ];

    private static async Task<List<FacetCount>> YearsAsync(
        IQueryable<FileEntry> files,
        CancellationToken cancellationToken
    )
    {
        var years = await files
            .Where(f => f.TakenAt != null)
            .GroupBy(f => f.TakenAt!.Value.Year)
            .Select(g => new { Year = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return
        [
            .. years
                .OrderByDescending(y => y.Year)
                .Take(MaxValues)
                .Select(y => new FacetCount($"{y.Year}", $"{PhotoFilter.TakenPrefix}{y.Year}", y.Count)),
        ];
    }

    /// <summary>The tags set on the files themselves (not those they inherit), hidden ones left out.</summary>
    private static async Task<List<FacetCount>> TagsAsync(
        IQueryable<FileEntry> files,
        TagGraph graph,
        CancellationToken cancellationToken
    )
    {
        var tags = await files
            .SelectMany(f => f.TagLinks)
            .GroupBy(l => l.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return
        [
            .. tags.Select(t => (Node: graph.Find(t.TagId), t.Count))
                .Where(t => t.Node is { IsHidden: false })
                .OrderByDescending(t => t.Count)
                .ThenBy(t => t.Node!.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxValues)
                .Select(t => new FacetCount(
                    graph.DisplayName(t.Node!),
                    SearchQuery.TagPrefixes[0] + SuggestedWord.Quoted(t.Node!.Name),
                    t.Count
                )),
        ];
    }
}
