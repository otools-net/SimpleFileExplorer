using System.Data.Common;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Search.Suggestions;

/// <summary>
/// Suggestions for the word being typed in the search box: term names and their fixed values, tags by name, artists
/// and extensions by their start, folders by the start of their name. Every query reads an index by prefix
/// (<see cref="PrefixPredicates"/>) and stops at <see cref="MaxPerKind"/>; all of them together stop at
/// <see cref="Timeout"/>, with what they found so far. Cameras, albums and genres have no index: not suggested.
/// </summary>
public sealed class SearchSuggestionService(IDbContextFactory<SfeDbContext> dbFactory, LibraryPaths paths)
{
    /// <summary>The most suggestions of each kind (terms, values, tags, folders).</summary>
    public const int MaxPerKind = 10;

    /// <summary>How long the suggestions of one word may take, by default.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(2);

    /// <summary>How long the suggestions of one word may take: then the ones found so far are given.</summary>
    public TimeSpan Timeout { get; init; } = DefaultTimeout;

    /// <returns>null when <see cref="SuggestAsk.Folder"/> is not a folder of the library.</returns>
    public async Task<IReadOnlyList<SearchSuggestion>?> SuggestAsync(
        SuggestAsk ask,
        CancellationToken cancellationToken = default
    )
    {
        if (!paths.TryResolve(ask.Folder, out var directory))
            return null;
        if (SuggestedWord.Of(ask.Text) is not { } word)
            return [];

        var found = new List<SearchSuggestion>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // CancelAfter(Zero) only starts a timer, which a quick read can beat: no time is no time at all.
        if (Timeout <= TimeSpan.Zero)
            await limit.CancelAsync();
        else
            limit.CancelAfter(Timeout);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(limit.Token);
            var reader = new Reader(db, paths, ask, directory, found);
            await (word.Term is null ? reader.WordAsync(word, limit.Token) : reader.TermAsync(word, limit.Token));
        }
        catch (Exception ex) when (OutOfTime(ex, limit, cancellationToken))
        {
            // What was found in time is given.
        }
        return found;
    }

    /// <summary>The time ran out (not the caller's cancellation): SQL Server tells it as a command error.</summary>
    private static bool OutOfTime(Exception ex, CancellationTokenSource limit, CancellationToken caller) =>
        ex is OperationCanceledException or DbException
        && limit.IsCancellationRequested
        && !caller.IsCancellationRequested;

    /// <summary>The queries of one word, adding to <c>found</c> as they go.</summary>
    private sealed class Reader(
        SfeDbContext db,
        LibraryPaths paths,
        SuggestAsk ask,
        string directory,
        List<SearchSuggestion> found
    )
    {
        /// <summary>A word alone: term names, tags, folders.</summary>
        public async Task WordAsync(SuggestedWord word, CancellationToken cancellationToken)
        {
            var value = word.Value;
            found.AddRange(
                SearchTermNames
                    .All.Where(t => t.Name.StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    .Take(MaxPerKind)
                    .Select(t => new SearchSuggestion(SuggestionKind.Term, word.Lead + t.Name, t.Name))
            );
            if (ask.Tags)
                await TagsAsync(word with { Prefix = SearchQuery.TagPrefixes[0] }, cancellationToken);
            // A folder is opened: excluding it or matching paths with it means nothing.
            if (!word.HasLead)
                await FoldersAsync(value, cancellationToken);
        }

        /// <summary>A term being typed: its values.</summary>
        public async Task TermAsync(SuggestedWord word, CancellationToken cancellationToken)
        {
            var term = word.Term!;
            if (term == SearchTermNames.All[0])
            {
                if (ask.Tags)
                    await TagsAsync(word, cancellationToken);
            }
            else if (term.Name == MusicFilter.ArtistPrefix)
            {
                await ArtistsAsync(word, cancellationToken);
            }
            else if (term.Name == SearchQuery.ExtensionPrefix)
            {
                await ExtensionsAsync(word, cancellationToken);
            }
            else
            {
                found.AddRange(
                    term.Values.Where(v => v.StartsWith(word.Value, StringComparison.OrdinalIgnoreCase))
                        .Select(v => new SearchSuggestion(SuggestionKind.Value, word.With(v), v))
                );
            }
        }

        /// <summary>Tags whose name, shorthand or alias starts with the value; every tag is listed by name.</summary>
        private async Task TagsAsync(SuggestedWord word, CancellationToken cancellationToken)
        {
            if (word.Term is null && word.Value.Length == 0)
                return;
            var graph = await TagGraph.LoadAsync(db, cancellationToken);
            found.AddRange(
                graph
                    .Nodes.Where(n =>
                        TagGraph
                            .Names(n)
                            .Any(name => name.StartsWith(word.Value, StringComparison.CurrentCultureIgnoreCase))
                    )
                    .OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(n => n.Id)
                    .Take(MaxPerKind)
                    .Select(n => new SearchSuggestion(SuggestionKind.Tag, word.With(n.Name), graph.DisplayName(n)))
            );
        }

        /// <summary>
        /// Artists starting with the value, on <c>IX_Files_Artist</c>, among the files the asker sees.
        /// </summary>
        private async Task ArtistsAsync(SuggestedWord word, CancellationToken cancellationToken)
        {
            var artists = await DistinctAsync(
                Visible(db.Files.Where(f => f.Artist != null)),
                f => f.Artist!,
                word.Value,
                cancellationToken
            );
            found.AddRange(artists.Select(a => new SearchSuggestion(SuggestionKind.Value, word.With(a), a)));
        }

        /// <summary>Extensions starting with the value, on <c>IX_Files_Extension</c>.</summary>
        private async Task ExtensionsAsync(SuggestedWord word, CancellationToken cancellationToken)
        {
            var extensions = await DistinctAsync(
                Visible(db.Files),
                f => f.Extension,
                "." + word.Value.TrimStart('.'),
                cancellationToken
            );
            found.AddRange(
                extensions
                    .Select(e => e.TrimStart('.').ToLowerInvariant())
                    .Where(e => e.Length > 0)
                    .Distinct()
                    .Select(e => new SearchSuggestion(SuggestionKind.Value, word.With(e), e))
            );
        }

        /// <summary>
        /// The first values of <paramref name="column"/> starting with <paramref name="prefix"/>, each read by a seek
        /// on the column's index past the one before: a <c>GROUP BY</c> would read every row of a value (all the
        /// <c>.jpg</c> files) before giving it.
        /// </summary>
        private async Task<List<string>> DistinctAsync(
            IQueryable<FileEntry> files,
            Expression<Func<FileEntry, string>> column,
            string prefix,
            CancellationToken cancellationToken
        )
        {
            var starting = files.Where(PrefixPredicates.StartsWith(db, column, prefix));
            var values = new List<string>();
            while (values.Count < MaxPerKind)
            {
                var next = values.Count == 0 ? starting : starting.Where(PrefixPredicates.After(column, values[^1]));
                var value = await next.OrderBy(column).Select(column).FirstOrDefaultAsync(cancellationToken);
                if (value is null)
                    break;
                values.Add(value);
            }
            return values;
        }

        /// <summary>Folders below the one searched whose name starts with the value, on the names' index.</summary>
        private async Task FoldersAsync(string value, CancellationToken cancellationToken)
        {
            if (value.Length == 0)
                return;
            var folders = await db
                .Directories.AsNoTracking()
                .Where(PrefixPredicates.StartsWith<DirectoryEntry>(db, d => d.Name, value))
                .Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, directory))
                .WhereVisible(db, ask.Visible, d => d.FullName, paths)
                .OrderBy(d => d.Name)
                .Take(MaxPerKind + 1)
                .Select(d => d.FullName)
                .ToListAsync(cancellationToken);
            found.AddRange(
                folders
                    .Select(paths.ToRelative)
                    .OfType<string>()
                    .Where(p => p.Length > 0 && p != paths.ToRelative(directory))
                    .Take(MaxPerKind)
                    .Select(p => new SearchSuggestion(
                        SuggestionKind.Folder,
                        Path.GetFileName(p),
                        Path.GetFileName(p),
                        p
                    ))
            );
        }

        /// <summary>The files below the folder searched that the asker sees.</summary>
        private IQueryable<FileEntry> Visible(IQueryable<FileEntry> files) =>
            files
                .AsNoTracking()
                .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, directory))
                .WhereVisible(db, ask.Visible, f => f.FullName, paths);
    }
}
