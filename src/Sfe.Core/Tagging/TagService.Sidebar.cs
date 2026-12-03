using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Browsing;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>The tag sidebar of <see cref="TagService"/>, and the searched and viewed tags it remembers.</summary>
public sealed partial class TagService
{
    private TagOptions Settings => options.CurrentValue.Tags;

    /// <summary>
    /// Most used tags, last searched tags, tags of the last viewed files, and random tags in none of those lists,
    /// as many of each as <paramref name="choice"/> says, the lists it switches off left empty.
    /// </summary>
    /// <param name="choice">What is shown; null = the library's settings.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <param name="visible">Where the asker may see files (folder rules): counts, hence the most used tags, count only
    /// those.</param>
    public async Task<TagSidebar> GetSidebarAsync(
        TagSidebarChoice? choice = null,
        CancellationToken cancellationToken = default,
        PathFilter? visible = null
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var graph = await TagGraph.LoadAsync(db, cancellationToken);
        var counts = await fileCounts.GetAsync(db, cancellationToken, visible);
        var shown = choice ?? TagSidebarChoice.From(Settings);
        return await TagSidebarLists.BuildAsync(db, graph, counts, shown, cancellationToken);
    }

    /// <summary>Forgets the searched and viewed tags.</summary>
    /// <returns>The number of tags that had history.</returns>
    public async Task<int> ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.TagActivity.ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Records that a search named these tags.</summary>
    public Task RecordSearchedAsync(IReadOnlyCollection<int> tagIds, CancellationToken cancellationToken = default) =>
        RecordActivityAsync(tagIds, (activity, now) => activity.LastSearchedAt = now, cancellationToken);

    /// <summary>Records that a file was viewed: its tags become the last viewed ones.</summary>
    /// <returns>false when the path is not an existing file of the library.</returns>
    public async Task<bool> RecordViewedAsync(string? relativePath, CancellationToken cancellationToken = default)
    {
        if (!TryResolveFile(relativePath, out var fullPath))
            return false;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tagIds = await db
            .FileTags.Where(l => l.File!.FullName == fullPath)
            .Select(l => l.TagId)
            .ToListAsync(cancellationToken);
        await RecordActivityAsync(tagIds, (activity, now) => activity.LastViewedAt = now, cancellationToken);
        return true;
    }

    private async Task RecordActivityAsync(
        IReadOnlyCollection<int> tagIds,
        Action<TagActivity, DateTime> update,
        CancellationToken cancellationToken
    )
    {
        if (tagIds.Count == 0 || !Settings.RecordHistory)
            return;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = tagIds.Distinct().ToList();
        var existing = await db
            .TagActivity.Where(a => ids.Contains(a.TagId))
            .ToDictionaryAsync(a => a.TagId, cancellationToken);
        var known = await db.Tags.Where(t => ids.Contains(t.Id)).Select(t => t.Id).ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var id in known)
        {
            if (!existing.TryGetValue(id, out var activity))
                db.TagActivity.Add(activity = new TagActivity { TagId = id });
            update(activity, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests recorded the same new tag at once: one of them wins, which is all a "last used" needs.
        }
    }
}
