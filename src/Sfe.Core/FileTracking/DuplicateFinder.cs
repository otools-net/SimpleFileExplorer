using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Groups of indexed files with the same size and fingerprint. The fingerprint (<see cref="Indexing.FileFingerprint"/>)
/// covers the first megabyte only, so two files of a group are identical with near certainty, not proof: files that
/// differ only further in (e.g. edited tags at the end of an audio file of the same size) look alike.
/// </summary>
public sealed class DuplicateFinder(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    MediaClassifier classifier,
    IOptionsMonitor<SfeOptions> options
)
{
    /// <summary>Most groups in a page.</summary>
    public const int MaxGroupsPerPage = 500;

    /// <summary>
    /// Files listed per group; a group of thousands of identical files only reports how many there are.
    /// </summary>
    public const int MaxFilesPerGroup = 100;

    private DuplicateOptions Settings => options.CurrentValue.FileTracking.Duplicates;

    /// <param name="relativeDirectory">Only files of this folder and below are compared; empty for the whole
    /// library.</param>
    /// <param name="after"><see cref="DuplicateResults.Next"/> of the previous page; null for the first one.</param>
    /// <param name="limit">Groups per page; null for the default, at most <see cref="MaxGroupsPerPage"/>.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <param name="visible">Where the asker may see files (folder rules): groups count only those; null =
    /// everywhere.</param>
    /// <returns>null when <paramref name="relativeDirectory"/> or <paramref name="after"/> is invalid.</returns>
    /// <remarks>
    /// Biggest files first (the most space to win back), paged by key on (size, fingerprint) like searches: the
    /// <c>(Size, Sha1)</c> index gives the groups in order, so no page sorts or skips the whole index.
    /// </remarks>
    public async Task<DuplicateResults?> FindAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (!paths.TryResolve(relativeDirectory, out var directory))
            return null;
        var cursor = after is null ? null : ParseCursor(after);
        if (after is not null && cursor is null)
            return null;

        var pageSize = Math.Clamp(limit ?? Settings.GroupsPerPage, 1, MaxGroupsPerPage);
        var minimumSize = Math.Max(0, Settings.MinimumKilobytes) * 1024L;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var isRoot = paths.ToRelative(directory) is "";
        var files = FilesCompared(db, directory, isRoot, minimumSize, visible);
        var groups = files
            .GroupBy(f => new { f.Size, f.Sha1 })
            .Where(g => g.Count() > 1)
            .Select(g => new
            {
                g.Key.Size,
                g.Key.Sha1,
                Count = g.Count(),
            });

        DuplicateSummary? summary = null;
        if (cursor is null)
        {
            // Groups only (few next to the files): the totals are added up here.
            var all = await groups.Select(g => new { g.Size, g.Count }).ToListAsync(cancellationToken);
            var unfingerprinted = await db.Files.CountAsync(f => f.Sha1 == null, cancellationToken);
            summary = Summarize([.. all.Select(g => (g.Size, g.Count))], unfingerprinted);
        }

        var paged = groups;
        if (cursor is var (afterSize, afterSha1))
        {
            paged = paged.Where(g =>
                g.Size < afterSize || (g.Size == afterSize && string.Compare(g.Sha1, afterSha1) < 0)
            );
        }

        var page = await paged
            .OrderByDescending(g => g.Size)
            .ThenByDescending(g => g.Sha1)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        List<(long Size, string Sha1, int Count)> shown =
        [
            .. page.Take(pageSize).Select(g => (g.Size, g.Sha1!, g.Count)),
        ];
        var results = await LoadGroupsAsync(db, files, shown, isRoot, cancellationToken);

        var hasMore = page.Count > pageSize;
        var next = hasMore ? FormatCursor(page[pageSize - 1].Size, page[pageSize - 1].Sha1!) : null;
        return Results(directory, results, next, summary, minimumSize);
    }

    private static DuplicateSummary Summarize(List<(long Size, int Count)> groups, int unfingerprinted) =>
        new(groups.Count, groups.Sum(g => g.Count), groups.Sum(g => g.Size * (g.Count - 1)), unfingerprinted);

    /// <summary>The groups of a page, with their first files; those left with fewer than two are left out.</summary>
    private async Task<List<DuplicateGroup>> LoadGroupsAsync(
        SfeDbContext db,
        IQueryable<FileEntry> files,
        List<(long Size, string Sha1, int Count)> groups,
        bool isRoot,
        CancellationToken cancellationToken
    )
    {
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var results = new List<DuplicateGroup>(groups.Count);
        foreach (var group in groups)
        {
            if (await LoadGroupAsync(files, group, isRoot, graph, cancellationToken) is { } found)
                results.Add(found);
        }

        return results;
    }

    /// <summary>
    /// The fingerprinted files of <paramref name="minimumSize"/> or more in <paramref name="directory"/>, where the
    /// asker may see them.
    /// </summary>
    private IQueryable<FileEntry> FilesCompared(
        SfeDbContext db,
        string directory,
        bool isRoot,
        long minimumSize,
        PathFilter? visible
    )
    {
        var files = db.Files.AsNoTracking().Where(f => f.Sha1 != null && f.Size >= minimumSize);
        // The whole library needs no path test: leaving it out keeps the query on the index. Rows of another root
        // (the setting changed) are dropped below.
        if (!isRoot)
            files = files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, directory));
        return files.WhereVisible(db, visible, f => f.FullName, paths);
    }

    /// <summary>The first files of a group, with their tags.</summary>
    /// <returns>null when fewer than two of its files are in the library.</returns>
    private async Task<DuplicateGroup?> LoadGroupAsync(
        IQueryable<FileEntry> files,
        (long Size, string Sha1, int Count) group,
        bool isRoot,
        TagGraph graph,
        CancellationToken cancellationToken
    )
    {
        var groupFiles = files.Where(f => f.Size == group.Size && f.Sha1 == group.Sha1);
        var rows = await groupFiles
            .OrderBy(f => f.FullName)
            .Take(MaxFilesPerGroup)
            .Select(f => new
            {
                f.FullName,
                f.Extension,
                f.Size,
                f.LastWriteTime,
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
            })
            .ToListAsync(cancellationToken);
        var items = rows.Select(r =>
                ToItem(r.FullName, r.Extension, r.Size, r.LastWriteTime, TagService.Summaries(graph, r.TagIds))
            )
            .OfType<LibraryItem>()
            .ToList();
        var count = isRoot ? group.Count - (rows.Count - items.Count) : group.Count;
        return count > 1 ? new DuplicateGroup(group.Size, group.Sha1, count, group.Size * (count - 1), items) : null;
    }

    private DuplicateResults Results(
        string directory,
        List<DuplicateGroup> groups,
        string? next,
        DuplicateSummary? summary,
        long minimumSize
    ) =>
        new(
            Path: paths.ToRelative(directory) ?? string.Empty,
            Groups: groups,
            HasMore: next is not null,
            Next: next,
            Summary: summary,
            Fingerprinting: options.CurrentValue.Scan.ComputeHashes,
            MinimumSize: minimumSize,
            CanRemove: Settings.AllowRemove,
            RemovesPermanently: options.CurrentValue.Files.DeletePermanently
        );

    /// <summary>A file of the index as a listing item; null when it is outside the library.</summary>
    internal LibraryItem? ToItem(
        string fullName,
        string? extension,
        long size,
        DateTime lastWriteTime,
        IReadOnlyList<TagSummary> tags
    )
    {
        var path = paths.ToRelative(fullName);
        if (path is null)
            return null;
        var slash = path.LastIndexOf('/');
        return new LibraryItem(
            Name: Path.GetFileName(fullName),
            Path: path,
            Kind: classifier.Classify(extension),
            Extension: LibraryBrowser.NormalizeExtension(extension),
            Size: size,
            Modified: new DateTimeOffset(DateTime.SpecifyKind(lastWriteTime, DateTimeKind.Local)),
            Directory: slash < 0 ? string.Empty : path[..slash],
            Tags: tags
        );
    }

    private static string FormatCursor(long size, string sha1) =>
        $"{size.ToString(CultureInfo.InvariantCulture)}:{sha1}";

    private static (long Size, string Sha1)? ParseCursor(string value)
    {
        var colon = value.IndexOf(':');
        return
            colon > 0
            && long.TryParse(value.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var size)
            && value.Length - colon - 1 is > 0 and <= 40
            ? (size, value[(colon + 1)..])
            : null;
    }
}
