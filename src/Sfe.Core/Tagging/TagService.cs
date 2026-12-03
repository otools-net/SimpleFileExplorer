using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>
/// Tags and file tagging, following TagStudio's library operations (<c>search_tags</c>, <c>add_tag</c>,
/// <c>update_tag</c>, <c>remove_tag</c>, <c>add_tags_to_entries</c>...). Tags are attached to indexed files: tagging a
/// file that is not indexed yet indexes its folder first.
/// </summary>
public sealed partial class TagService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    DirectoryIndexer indexer,
    FolderDefaultTags defaultTags,
    TagFileCounts fileCounts,
    IOptionsMonitor<SfeOptions> options
)
{
    /// <summary>Most files one change of their tags may list.</summary>
    public const int MaxFilesPerChange = 1000;

    /// <summary>
    /// Tags whose name, shorthand or alias contains <paramref name="text"/>. As in TagStudio, names starting with
    /// the text come first (shortest first), and tags inheriting from a match are listed separately.
    /// </summary>
    /// <param name="text">The text searched for; null or blank for every tag, by name.</param>
    /// <param name="limit">Most tags listed.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <param name="visible">Where the asker may see files (folder rules): file counts count only those; null =
    /// everywhere.</param>
    public async Task<TagSearchResults> SearchAsync(
        string? text,
        int limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var counts = await fileCounts.GetAsync(db, cancellationToken, visible);
        text = text?.Trim() ?? string.Empty;

        if (text.Length == 0)
        {
            var all = graph
                .Nodes.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(n => n.Id)
                .Take(limit)
                .Select(n => Details(graph, n, counts))
                .ToList();
            return new TagSearchResults(all, []);
        }

        var matches = graph
            .Nodes.Select(node =>
                (
                    node,
                    key: TagGraph
                        .Names(node)
                        .Where(name => name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                        .Select(name => MatchKey(name, text))
                        .DefaultIfEmpty()
                        .Min()
                )
            )
            .Where(m => m.key.Name is not null)
            .OrderBy(m => m.key)
            .ThenBy(m => m.node.Id)
            .Select(m => m.node)
            .Take(limit)
            .ToList();

        var matchIds = matches.Select(m => m.Id).ToHashSet();
        var descendants = new HashSet<int>();
        foreach (var match in matches)
        {
            if (matchIds.Count + descendants.Count >= limit)
                break;
            descendants.UnionWith(graph.SelfAndDescendants(match.Id).Where(id => !matchIds.Contains(id)));
        }

        return new TagSearchResults(
            matches.Select(n => Details(graph, n, counts)).ToList(),
            descendants
                .Select(id => graph.Find(id)!)
                .OrderBy(n => MatchKey(n.Name, text))
                .Take(Math.Max(0, limit - matchIds.Count))
                .Select(n => Details(graph, n, counts))
                .ToList()
        );
    }

    /// <summary>Sort key of a name containing the search text: prefix matches first, shortest first.</summary>
    private static (int Rank, int Length, string? Name) MatchKey(string name, string text) =>
        name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)
            ? (0, name.Length, name.ToLowerInvariant())
            : (1, 0, name.ToLowerInvariant());

    /// <param name="id">The tag's id.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">Where the asker may see files (folder rules): the file count counts only those.</param>
    public async Task<TagDetails?> GetAsync(
        int id,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        return graph.Find(id) is { } node
            ? Details(graph, node, await fileCounts.GetAsync(db, cancellationToken, visible))
            : null;
    }

    /// <summary>Makes a tag, after checking its values.</summary>
    public async Task<TagEditResult> CreateAsync(TagInput input, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        if (Validate(graph, input, id: null) is { } invalid)
            return invalid;

        var tag = new Tag();
        Apply(db, tag, input);
        db.Tags.Add(tag);
        await db.SaveChangesAsync(cancellationToken);

        return new TagEditResult(TagEditStatus.Ok, await GetAsync(tag.Id, cancellationToken));
    }

    /// <summary>Changes a tag's values, after checking them.</summary>
    public async Task<TagEditResult> UpdateAsync(int id, TagInput input, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tag = await db
            .Tags.Include(t => t.Aliases)
            .Include(t => t.ParentLinks)
            // Few joined rows: one round trip beats split queries (stated: no MultipleCollectionIncludeWarning).
            .AsSingleQuery()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (tag is null)
            return TagEditResult.NotFound;

        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        if (Validate(graph, input, id) is { } invalid)
            return invalid;

        Apply(db, tag, input);
        await db.SaveChangesAsync(cancellationToken);

        return new TagEditResult(TagEditStatus.Ok, await GetAsync(id, cancellationToken));
    }

    /// <summary>
    /// Deletes a tag, its aliases, its links to other tags and to files (connection files too, first, by batches), and
    /// where it is a folder's default. Built-in tags cannot be deleted.
    /// </summary>
    public async Task<TagDeleteStatus> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (BuiltInTags.IsBuiltIn(id))
            return TagDeleteStatus.BuiltIn;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Tags.AnyAsync(t => t.Id == id, cancellationToken))
            return TagDeleteStatus.NotFound;

        // Same steps as TagStudio's remove_tag; the links to other tags have no cascade (see SfeDbContext).
        await Connections.Indexing.IndexTags.RemoteFileTagRows.DeleteTagAsync(db, id, cancellationToken); // batches
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.TagParents.Where(p => p.ParentId == id || p.ChildId == id).ExecuteDeleteAsync(cancellationToken);
            await db.TagActivity.Where(a => a.TagId == id).ExecuteDeleteAsync(cancellationToken);
            await db
                .Tags.Where(t => t.DisambiguationId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.DisambiguationId, (int?)null), cancellationToken);
            await db.TagAliases.Where(a => a.TagId == id).ExecuteDeleteAsync(cancellationToken);
            await db.FileTags.Where(l => l.TagId == id).ExecuteDeleteAsync(cancellationToken);
            await db.MissingFileTags.Where(l => l.TagId == id).ExecuteDeleteAsync(cancellationToken);
            await db.FolderDefaultTags.Where(d => d.TagId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Tags.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });

        InvalidateFileCounts();
        defaultTags.Invalidate();
        return TagDeleteStatus.Deleted;
    }

    /// <returns>null when <paramref name="input"/> is valid.</returns>
    private static TagEditResult? Validate(TagGraph graph, TagInput input, int? id)
    {
        var name = input.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            return TagEditResult.Invalid("name", "A tag needs a name.");
        if (name.Length > SfeDbContext.MaxTagNameLength)
        {
            return TagEditResult.Invalid(
                "name",
                $"Tag names are limited to {SfeDbContext.MaxTagNameLength} characters."
            );
        }

        if (input.Shorthand?.Trim().Length > SfeDbContext.MaxTagNameLength)
        {
            return TagEditResult.Invalid(
                "shorthand",
                $"Shorthands are limited to {SfeDbContext.MaxTagNameLength} characters."
            );
        }

        if (input.Aliases?.Any(a => a?.Trim().Length > SfeDbContext.MaxTagNameLength) == true)
        {
            return TagEditResult.Invalid(
                "aliases",
                $"Aliases are limited to {SfeDbContext.MaxTagNameLength} characters."
            );
        }

        if (!string.IsNullOrWhiteSpace(input.Color) && !TagColors.IsDefined(input.Color))
            return TagEditResult.Invalid("color", $"Unknown colour “{input.Color}”.");

        var parents = input.ParentIds ?? [];
        foreach (var parent in parents.Where(p => !graph.Contains(p)))
            return TagEditResult.Invalid("parentIds", $"Parent tag {parent} does not exist.");

        if (id is { } self)
        {
            // A parent that already inherits from this tag would make the hierarchy loop.
            var descendants = graph.SelfAndDescendants(self);
            foreach (var loop in parents.Where(descendants.Contains))
            {
                return TagEditResult.Invalid(
                    "parentIds",
                    loop == self
                        ? "A tag cannot be its own parent."
                        : $"“{graph.DisplayName(graph.Find(loop)!)}” already inherits from this tag, "
                            + $"so it cannot also be its parent."
                );
            }
        }

        return null;
    }

    /// <summary>
    /// Copies <paramref name="input"/> to a tracked tag, trimming names and dropping duplicate aliases.
    /// </summary>
    private static void Apply(SfeDbContext db, Tag tag, TagInput input)
    {
        tag.Name = input.Name.Trim();
        tag.Shorthand = string.IsNullOrWhiteSpace(input.Shorthand) ? null : input.Shorthand.Trim();
        tag.Color = string.IsNullOrWhiteSpace(input.Color) ? null : input.Color;
        tag.IsCategory = input.IsCategory;
        tag.IsHidden = input.IsHidden;

        var parentIds = (input.ParentIds ?? []).Distinct().ToList();
        // As in TagStudio, the disambiguation parent is dropped when it is no longer a parent.
        tag.DisambiguationId = input.DisambiguationId is { } d && parentIds.Contains(d) ? d : null;

        // Links are removed explicitly: EF Core only deletes orphans of cascading relationships.
        foreach (var link in tag.ParentLinks.Where(l => !parentIds.Contains(l.ParentId)).ToList())
        {
            tag.ParentLinks.Remove(link);
            db.TagParents.Remove(link);
        }

        foreach (var parentId in parentIds.Where(p => tag.ParentLinks.All(l => l.ParentId != p)))
            tag.ParentLinks.Add(new TagParent { ParentId = parentId });

        var aliases = (input.Aliases ?? [])
            .Select(a => a?.Trim())
            .OfType<string>()
            .Where(a => a.Length > 0)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        foreach (var alias in tag.Aliases.Where(a => !aliases.Contains(a.Name)).ToList())
        {
            tag.Aliases.Remove(alias);
            db.TagAliases.Remove(alias);
        }

        foreach (var alias in aliases.Where(a => tag.Aliases.All(existing => existing.Name != a)))
            tag.Aliases.Add(new TagAlias { Name = alias });
    }

    private static TagDetails Details(TagGraph graph, TagGraph.Node node, IReadOnlyDictionary<int, int> counts) =>
        new(
            node.Id,
            node.Name,
            node.Shorthand,
            graph.DisplayName(node),
            node.Color,
            node.IsCategory,
            node.IsHidden,
            BuiltInTags.IsBuiltIn(node.Id),
            node.DisambiguationId,
            node.Aliases.Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
            TagGraph.Sort(node.Parents.Select(graph.Summary).OfType<TagSummary>()),
            counts.GetValueOrDefault(node.Id)
        );

    /// <summary>Drops the cached counts: file-tag links changed (also used by relinking).</summary>
    public void InvalidateFileCounts() => fileCounts.Invalidate();
}
