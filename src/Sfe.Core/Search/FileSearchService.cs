using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>Searches the file index.</summary>
public sealed class FileSearchService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    MediaClassifier classifier,
    TagService tags,
    SearchTermSettings settings
)
{
    /// <summary>
    /// The first page counts the matches (for the listing's progress), up to this many: a count stops reading once it
    /// gets there instead of going through every match of a broad search over millions of files.
    /// </summary>
    public const int CountLimit = 10_000;

    private static readonly Expression<Func<FileEntry, Row>> ToRow = f => new Row(
        f.FullName,
        f.Name,
        f.Extension,
        f.Size,
        f.LastWriteTime,
        f.Width,
        f.Height,
        f.Duration,
        f.Pixels,
        f.Rating,
        f.TakenAt,
        new MusicColumns(
            f.MusicTagsVersion,
            f.TrackTitle,
            f.Artist,
            f.AlbumArtist,
            f.Album,
            f.TrackNumber,
            f.DiscNumber,
            f.ReleaseYear,
            f.Genre
        ),
        f.TagLinks.Select(l => l.TagId).ToList()
    );

    /// <returns>null when <see cref="SearchAsk.Folder"/> or <see cref="SearchAsk.After"/> is not valid.</returns>
    /// <remarks>
    /// Results are paged by key (<see cref="SearchPages"/>). The cursor of the path sort is the last path; the other
    /// sorts put the last value before it.
    /// </remarks>
    public async Task<SearchResults?> SearchAsync(SearchAsk ask, CancellationToken cancellationToken = default)
    {
        var (sort, descending) = ask.Order;
        var limit = ask.Limit;
        if (!paths.TryResolve(ask.Folder, out var directory))
            return null;
        SearchCursor? cursor = null;
        if (ask.After is not null && (cursor = ParseCursor(ask.After, sort)) is null)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var parsed = SearchQuery.Parse(ask.Query);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var terms = SearchTagTerms.Of(parsed, graph);
        var files = Matches(db, parsed, terms, directory, ask.Accounts)
            .WhereVisible(db, ask.Visible, f => f.FullName, paths);
        if (ask.PicturesAndVideos)
            files = OnlyPicturesAndVideos(files);

        // The tags the search names (not their descendants) become the "last searched" ones. Next pages of the same
        // search don't count again, nor count the matches again.
        int? total = null;
        if (cursor is null)
        {
            await tags.RecordSearchedAsync(terms.Wanted.SelectMany(graph.Resolve).ToHashSet(), cancellationToken);
            // Unordered on purpose (see SfeDatabase.Configure): ordering would sort every match just to count them.
            total = await files.Take(CountLimit + 1).CountAsync(cancellationToken);
        }

        // Fetch one extra row to know whether another page exists without a COUNT query.
        var page = new SearchPageAsk(sort, descending, cursor, limit + 1);
        var rows = await SearchPages.ReadAsync(files, page, ToRow, cancellationToken);

        var items = new List<LibraryItem>(Math.Min(rows.Count, limit));
        foreach (var row in rows.Take(limit))
        {
            if (paths.ToRelative(row.FullName) is { } path)
                items.Add(ToItem(row, path, graph));
        }

        string? next = null;
        if (rows.Count > limit && paths.ToRelative(rows[limit - 1].FullName) is { } lastPath)
            next = SearchCursor.Of(sort, rows[limit - 1], lastPath);

        return new SearchResults(
            Query: ask.Query ?? string.Empty,
            Path: paths.ToRelative(directory) ?? string.Empty,
            Items: items,
            Limit: limit,
            HasMore: next is not null,
            Next: next,
            Total: total is null ? null : Math.Min(total.Value, CountLimit),
            TotalCapped: total > CountLimit
        );
    }

    /// <summary>
    /// The indexed files a search matches in <paramref name="directory"/> and below, unordered: what a search lists,
    /// and what tagging the results of a search changes (<see cref="ScopeTagger"/>), which leaves out what folder rules
    /// hide itself. <c>fav:</c> and <c>watched:</c> read the marks of <c>accounts</c>; none: nobody's.
    /// </summary>
    public IQueryable<FileEntry> Matches(
        SfeDbContext db,
        TagGraph graph,
        string? query,
        string directory,
        SearchAccounts accounts = default
    )
    {
        var parsed = SearchQuery.Parse(query);
        return Matches(db, parsed, SearchTagTerms.Of(parsed, graph), directory, accounts);
    }

    /// <summary>
    /// The pictures and videos a search of <paramref name="ask"/> matches (its query, folder, folder rules and
    /// account; not its page), unordered: what the timeline counts and lists. <paramref name="directory"/> is the
    /// folder's full path.
    /// </summary>
    public IQueryable<FileEntry> PicturesAndVideos(SfeDbContext db, TagGraph graph, SearchAsk ask, string directory) =>
        OnlyPicturesAndVideos(
            Matches(db, graph, ask.Query, directory, ask.Accounts).WhereVisible(db, ask.Visible, f => f.FullName, paths)
        );

    /// <summary>
    /// The first <paramref name="count"/> files of <paramref name="ordered"/> as listed items, with their tags; files
    /// outside the library's folder are left out.
    /// </summary>
    public async Task<List<LibraryItem>> ItemsAsync(
        IQueryable<FileEntry> ordered,
        int count,
        TagGraph graph,
        CancellationToken cancellationToken
    )
    {
        var rows = await ordered.Take(count).Select(ToRow).ToListAsync(cancellationToken);
        var items = new List<LibraryItem>(rows.Count);
        foreach (var row in rows)
        {
            if (paths.ToRelative(row.FullName) is { } path)
                items.Add(ToItem(row, path, graph));
        }
        return items;
    }

    private IQueryable<FileEntry> OnlyPicturesAndVideos(IQueryable<FileEntry> files)
    {
        var kinds = settings.MediaKinds();
        return files.Where(SearchPredicateBuilder.HasExtension<FileEntry>([.. kinds.Images, .. kinds.Videos]));
    }

    private IQueryable<FileEntry> Matches(
        SfeDbContext db,
        SearchQuery parsed,
        SearchTagTerms terms,
        string directory,
        SearchAccounts accounts
    )
    {
        var predicate = SearchPredicateBuilder.Build<FileEntry>(
            parsed,
            terms.Resolve,
            settings.HighResolution(),
            settings.MediaKinds(),
            accounts
        );
        var files = db
            .Files.AsNoTracking()
            .Where(predicate)
            .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, directory));

        if (terms.HiddenIds is { } hiddenIds)
            files = files.Where(f => !f.TagLinks.Any(l => hiddenIds.Contains(l.TagId)));
        return files;
    }

    private LibraryItem ToItem(Row row, string path, TagGraph graph)
    {
        var slash = path.LastIndexOf('/');
        var sized = row.Width > 0 && row.Height > 0;
        return new LibraryItem(
            Name: Path.GetFileName(row.FullName),
            Path: path,
            Kind: classifier.Classify(row.Extension),
            Extension: LibraryBrowser.NormalizeExtension(row.Extension),
            Size: row.Size,
            Modified: new DateTimeOffset(DateTime.SpecifyKind(row.LastWriteTime, DateTimeKind.Local)),
            Directory: slash < 0 ? string.Empty : path[..slash],
            Tags: TagService.Summaries(graph, row.TagIds),
            Width: sized ? row.Width : null,
            Height: sized ? row.Height : null,
            Duration: row.Duration > 0 ? row.Duration : null,
            Rating: row.Rating,
            TakenAt: row.TakenAt,
            Music: row.Music.Tags()
        );
    }

    private SearchCursor? ParseCursor(string after, SortField sort) =>
        SearchCursor.Parse(
            after,
            sort,
            path => paths.TryResolve(path, out var fullName) ? fullName : null,
            FileEntry.SortNameMayBeMissing
        );

    private sealed record Row(
        string FullName,
        string Name,
        string Extension,
        long Size,
        DateTime LastWriteTime,
        int? Width,
        int? Height,
        double? Duration,
        long? Pixels,
        int? Rating,
        DateTime? TakenAt,
        MusicColumns Music,
        List<int> TagIds
    ) : ISearchRow
    {
        string? ISearchRow.SortName => Name;

        string? ISearchRow.Artist => Music.Artist;
    }
}
