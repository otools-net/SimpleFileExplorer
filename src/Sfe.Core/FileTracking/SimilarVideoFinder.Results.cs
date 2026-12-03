using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using static Otools.Net.Sfe.Core.FileTracking.SimilarVideoGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>The pages of the last comparison's groups (see <see cref="SimilarVideoFinder"/>).</summary>
public sealed partial class SimilarVideoFinder
{
    /// <param name="relativeDirectory">Only groups with a video in this folder (or below) are listed; empty for
    /// all.</param>
    /// <param name="after"><see cref="SimilarVideoResults.Next"/> of the previous page; null for the first one.</param>
    /// <param name="limit">Groups per page; null for the default.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): the other videos are left out of the groups, and groups with
    /// fewer than two left out of the list; null = everywhere.
    /// </param>
    /// <returns>null when <paramref name="relativeDirectory"/> is invalid, or <paramref name="after"/> is not a page of
    /// the last comparison.</returns>
    public async Task<SimilarVideoResults?> FindAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (!paths.TryResolve(relativeDirectory, out var directory))
            return null;

        var status = Status;
        var snapshot = _snapshot;
        var path = paths.ToRelative(directory) ?? string.Empty;
        var trickplayEnabled = options.CurrentValue.Trickplay.Enabled;
        if (snapshot is null)
        {
            return after is null
                ? new SimilarVideoResults(path, status, null, [], false, null, trickplayEnabled)
                : null;
        }

        var start = 0;
        if (after is not null && !TryReadCursor(after, snapshot, out start))
            return null;

        var groups = GroupsShown(snapshot, directory, path, visible);
        var pageSize = Math.Clamp(
            limit ?? options.CurrentValue.FileTracking.Duplicates.GroupsPerPage,
            1,
            DuplicateFinder.MaxGroupsPerPage
        );
        var page = groups.Skip(start).Take(pageSize).ToList();

        var summary = after is null ? Summarize(groups, snapshot) : null;
        var results = await LoadAsync(page, cancellationToken);
        var hasMore = start + page.Count < groups.Count;
        return new SimilarVideoResults(
            Path: path,
            Status: status,
            Summary: summary,
            Groups: results,
            HasMore: hasMore,
            Next: hasMore ? $"{snapshot.Run}:{start + page.Count}" : null,
            TrickplayEnabled: trickplayEnabled
        );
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

    /// <summary>The groups with a video in <paramref name="directory"/>, cut to what the asker may see.</summary>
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
                    g.Videos.Any(v => v.FullName.StartsWith(prefix, LibraryPaths.PathComparison))
                ),
            ];
        if (visible is { IsEverything: false })
            groups = [.. groups.Select(g => Visible(g, visible)).OfType<StoredGroup>()];
        return groups;
    }

    private static SimilarVideoSummary Summarize(IReadOnlyList<StoredGroup> groups, Snapshot snapshot) =>
        new(
            groups.Count,
            groups.Sum(g => g.Videos.Count),
            groups.Sum(g => g.WastedBytes),
            snapshot.Videos,
            snapshot.Compared,
            snapshot.MinimumPercent
        );

    /// <summary>The group with only the videos the asker may see; null when fewer than two are left.</summary>
    private StoredGroup? Visible(StoredGroup group, PathFilter visible)
    {
        var videos = group
            .Videos.Where(v => paths.ToRelative(v.FullName) is { } relative && visible.Includes(relative))
            .ToList();
        if (videos.Count == group.Videos.Count)
            return group;
        return videos.Count < 2 ? null : SimilarVideoGroups.Of(videos);
    }

    /// <summary>
    /// The groups' videos as they are indexed now, with their tags; videos no longer indexed are left out.
    /// </summary>
    private async Task<List<SimilarVideoGroup>> LoadAsync(List<StoredGroup> page, CancellationToken cancellationToken)
    {
        List<int> ids = [.. page.SelectMany(g => g.Videos.Take(DuplicateFinder.MaxFilesPerGroup)).Select(v => v.Id)];
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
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
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
            })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);

        var results = new List<SimilarVideoGroup>(page.Count);
        foreach (var group in page)
        {
            List<SimilarVideo> videos = [];
            foreach (var video in group.Videos.Take(DuplicateFinder.MaxFilesPerGroup))
            {
                if (
                    rows.TryGetValue(video.Id, out var row)
                    && string.Equals(row.FullName, video.FullName, LibraryPaths.PathComparison)
                    && duplicates.ToItem(
                        row.FullName,
                        row.Extension,
                        row.Size,
                        row.LastWriteTime,
                        TagService.Summaries(graph, row.TagIds)
                    )
                        is { } item
                )
                {
                    videos.Add(new SimilarVideo(item, video.Match, video.Duration));
                }
            }

            if (videos.Count > 1)
                results.Add(new SimilarVideoGroup(group.Videos.Count, group.WastedBytes, videos));
        }

        return results;
    }
}
