using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Paths;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>The pages of the last comparison's groups (see <see cref="SimilarPictureFinder"/>).</summary>
public sealed partial class SimilarPictureFinder
{
    /// <summary>The group of each picture of the last comparison, by full path.</summary>
    private Dictionary<string, StoredGroup> _members = new(LibraryPaths.PathComparer);

    /// <param name="relativeDirectory">Only groups with a picture in this folder (or below) are listed; empty for
    /// all.</param>
    /// <param name="after"><see cref="SimilarPictureResults.Next"/> of the previous page; null for the first
    /// one.</param>
    /// <param name="limit">Groups per page; null for the default.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">
    /// Where the asker may see files (folder rules): the other pictures are left out of the groups, and groups with
    /// fewer than two left out of the list; null = everywhere.
    /// </param>
    /// <returns>null when <paramref name="relativeDirectory"/> is invalid, or <paramref name="after"/> is not a page of
    /// the last comparison.</returns>
    public async Task<SimilarPictureResults?> FindAsync(
        string? relativeDirectory,
        string? after,
        int? limit,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        if (await PageAsync(relativeDirectory, after, limit, visible, cancellationToken) is not { } page)
            return null;
        var available = hashes.CanHash;
        var settings = Services.Options.CurrentValue;
        var canRemove = settings.FileTracking.Duplicates.AllowRemove;
        var permanently = settings.Files.DeletePermanently;
        if (page is not { Snapshot: { } snapshot, Shown: { } shown })
        {
            return new SimilarPictureResults(
                page.Path,
                page.Status,
                null,
                [],
                false,
                null,
                available,
                canRemove,
                permanently
            );
        }

        return new SimilarPictureResults(
            Path: page.Path,
            Status: page.Status,
            Summary: page.IsFirst ? Summarize(shown, snapshot) : null,
            Groups:
            [
                .. page.Groups.Select(g => new SimilarPictureGroup(
                    g.Stored.Members.Count,
                    g.Stored.WastedBytes,
                    [.. g.Members.Select(m => new SimilarPicture(m.Item, m.Stored.Match, m.Width, m.Height))]
                )),
            ],
            HasMore: page.Next is not null,
            Next: page.Next,
            ThumbnailsAvailable: available,
            CanRemove: canRemove,
            RemovesPermanently: permanently
        );
    }

    private SimilarPictureSummary Summarize(IReadOnlyList<StoredGroup> groups, Snapshot snapshot) =>
        new(
            groups.Count,
            groups.Sum(g => g.Members.Count),
            groups.Sum(g => g.WastedBytes),
            snapshot.Compared,
            Volatile.Read(ref _waiting),
            snapshot.MinimumPercent
        );

    /// <summary>
    /// The last comparison put both pictures in one group: removing one keeps the other (<c>POST
    /// similar-pictures/remove</c>), so that the route can't delete any two files.
    /// </summary>
    /// <param name="fullPath">One picture.</param>
    /// <param name="otherFullPath">The other one.</param>
    public bool AreGrouped(string fullPath, string otherFullPath)
    {
        var members = Volatile.Read(ref _members);
        return members.TryGetValue(fullPath, out var group)
            && members.TryGetValue(otherFullPath, out var other)
            && ReferenceEquals(group, other);
    }

    /// <summary>Makes the groups of a comparison the ones <see cref="AreGrouped"/> looks in.</summary>
    private void PublishMembers(List<StoredGroup> groups)
    {
        var members = new Dictionary<string, StoredGroup>(LibraryPaths.PathComparer);
        foreach (var group in groups)
        {
            foreach (var member in group.Members)
                members[member.FullName] = group;
        }

        Volatile.Write(ref _members, members);
    }
}
