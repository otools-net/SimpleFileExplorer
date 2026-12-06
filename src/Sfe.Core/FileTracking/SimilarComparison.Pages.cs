using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>The pages of the last comparison's groups (see <see cref="SimilarComparison"/>).</summary>
public abstract partial class SimilarComparison
{
    /// <summary>A file of a page as it is indexed now.</summary>
    /// <param name="Stored">The file as it was compared.</param>
    /// <param name="Item">The file as listed.</param>
    /// <param name="Width">Its width in pixels, when known.</param>
    /// <param name="Height">Its height in pixels, when known.</param>
    private protected sealed record LoadedMember(StoredMember Stored, LibraryItem Item, int? Width, int? Height);

    /// <summary>A group of a page: its files still indexed where they were, at most
    /// <see cref="DuplicateFinder.MaxFilesPerGroup"/>.</summary>
    private protected sealed record LoadedGroup(StoredGroup Stored, IReadOnlyList<LoadedMember> Members);

    /// <summary>A page of groups.</summary>
    /// <param name="Path">The folder asked for, relative to the library root.</param>
    /// <param name="Status">The comparison running, or the last one.</param>
    /// <param name="Snapshot">The last comparison completed; null before any.</param>
    /// <param name="Shown">Every group of the folder the asker sees; null before any comparison.</param>
    /// <param name="Groups">The page's groups.</param>
    /// <param name="Next">Value of the <c>after</c> parameter for the next page; null on the last page.</param>
    /// <param name="IsFirst">The first page (it carries the totals).</param>
    private protected sealed record Page(
        string Path,
        SimilarVideoStatus Status,
        Snapshot? Snapshot,
        IReadOnlyList<StoredGroup>? Shown,
        IReadOnlyList<LoadedGroup> Groups,
        string? Next,
        bool IsFirst
    );

    /// <param name="relativeDirectory">Only groups with a file in this folder (or below) are listed; empty for
    /// all.</param>
    /// <param name="after">The <c>Next</c> of the previous page; null for the first one.</param>
    /// <param name="limit">Groups per page; null for the default.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): the other files are left out of the groups, and groups with
    /// fewer than two left out of the list; null = everywhere.
    /// </param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <returns>null when <paramref name="relativeDirectory"/> is invalid, or <paramref name="after"/> is not a page of
    /// the last comparison.</returns>
    private protected async Task<Page?> PageAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        PathFilter? visible,
        CancellationToken cancellationToken
    )
    {
        var paths = Services.Paths;
        if (!paths.TryResolve(relativeDirectory, out var directory))
            return null;

        var status = Status;
        var snapshot = LastSnapshot;
        var path = paths.ToRelative(directory) ?? string.Empty;
        if (snapshot is null)
            return after is null ? new Page(path, status, null, null, [], null, true) : null;

        var start = 0;
        if (after is not null && !TryReadCursor(after, snapshot, out start))
            return null;

        var groups = GroupsShown(snapshot, directory, path, visible);
        var pageSize = Math.Clamp(
            limit ?? Services.Options.CurrentValue.FileTracking.Duplicates.GroupsPerPage,
            1,
            DuplicateFinder.MaxGroupsPerPage
        );
        var page = groups.Skip(start).Take(pageSize).ToList();
        var loaded = await LoadAsync(page, cancellationToken);
        var hasMore = start + page.Count < groups.Count;
        var next = hasMore ? $"{snapshot.Run}:{start + page.Count}" : null;
        return new Page(path, status, snapshot, groups, loaded, next, after is null);
    }

    /// <summary>Reads a page cursor, <c>run:start</c>.</summary>
    /// <returns>false when it is not one of <paramref name="snapshot"/>'s comparison.</returns>
    private static bool TryReadCursor(string after, Snapshot snapshot, out int start)
    {
        start = 0;
        var colon = after.IndexOf(':');
        return colon > 0
            && int.TryParse(after.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var run)
            && run == snapshot.Run
            && int.TryParse(after.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out start);
    }

    /// <summary>The groups with a file in <paramref name="directory"/>, cut to what the asker may see.</summary>
    private IReadOnlyList<StoredGroup> GroupsShown(
        Snapshot snapshot,
        string directory,
        string path,
        PathFilter? visible
    )
    {
        var prefix = Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;
        var groups = path is ""
            ? snapshot.Groups
            :
            [
                .. snapshot.Groups.Where(g =>
                    g.Members.Any(v => v.FullName.StartsWith(prefix, LibraryPaths.PathComparison))
                ),
            ];
        if (visible is { IsEverything: false })
            groups = [.. groups.Select(g => Visible(g, visible)).OfType<StoredGroup>()];
        return groups;
    }

    /// <summary>The group with only the files the asker may see; null when fewer than two are left.</summary>
    private StoredGroup? Visible(StoredGroup group, PathFilter visible)
    {
        var members = group
            .Members.Where(v => Services.Paths.ToRelative(v.FullName) is { } relative && visible.Includes(relative))
            .ToList();
        if (members.Count == group.Members.Count)
            return group;
        return members.Count < 2 ? null : SimilarGroups.Of(members);
    }

    /// <summary>
    /// The groups' files as they are indexed now, with their tags; files no longer indexed are left out, and groups
    /// with fewer than two files left.
    /// </summary>
    private async Task<List<LoadedGroup>> LoadAsync(List<StoredGroup> page, CancellationToken cancellationToken)
    {
        List<int> ids = [.. page.SelectMany(g => g.Members.Take(DuplicateFinder.MaxFilesPerGroup)).Select(v => v.Id)];
        await using var db = await Services.DbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db
            .Files.AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .Select(f => new
            {
                f.Id,
                f.FullName,
                f.Extension,
                f.Size,
                f.LastWriteTime,
                f.Width,
                f.Height,
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
            })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);

        var results = new List<LoadedGroup>(page.Count);
        foreach (var group in page)
        {
            List<LoadedMember> members = [];
            foreach (var member in group.Members.Take(DuplicateFinder.MaxFilesPerGroup))
            {
                if (
                    rows.TryGetValue(member.Id, out var row)
                    && string.Equals(row.FullName, member.FullName, LibraryPaths.PathComparison)
                    && Services.Duplicates.ToItem(
                        row.FullName,
                        row.Extension,
                        row.Size,
                        row.LastWriteTime,
                        TagService.Summaries(graph, row.TagIds)
                    )
                        is { } item
                )
                {
                    members.Add(new LoadedMember(member, item, row.Width, row.Height));
                }
            }

            if (members.Count > 1)
                results.Add(new LoadedGroup(group, members));
        }

        return results;
    }
}
