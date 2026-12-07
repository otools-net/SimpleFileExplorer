using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// The moments marked in the library's videos (agents/docs/features/video-markers.md): each account's own, and those
/// shared with everyone. Kept on the index's rows, so a video not indexed yet is indexed (its folder only) first, as
/// for favourites; the markers follow the file through moves and go when it is deleted.
/// </summary>
public sealed class VideoMarkerService(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    MarkTargets targets,
    TimeProvider clock
)
{
    /// <summary>Markers one account may have on a video, and shared markers a video may have.</summary>
    public const int MaxPerVideo = 200;

    private const string Unindexable = "So it can't have markers.";

    /// <summary>
    /// The markers of the video at <paramref name="fullPath"/> that <paramref name="userId"/> sees: the shared ones and
    /// its own (only the shared ones without an account), by time.
    /// </summary>
    public async Task<IReadOnlyList<VideoMarker>> ListAsync(
        string fullPath,
        int? userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var fileId = await db
            .Files.Where(f => f.FullName == fullPath)
            .Select(f => (int?)f.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (fileId is null)
            return [];
        return await db
            .VideoMarkers.Where(m => m.FileId == fileId && (m.UserId == null || m.UserId == userId))
            .OrderBy(m => m.Seconds)
            .ThenBy(m => m.Id)
            .Take(2 * MaxPerVideo)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Adds a marker to the video at <paramref name="path"/>: <paramref name="userId"/>'s own, or shared when
    /// <paramref name="shared"/>.
    /// </summary>
    /// <returns>The marker, or the errors (the file can't be indexed, it has too many markers).</returns>
    public async Task<(VideoMarker? Marker, IReadOnlyDictionary<string, string[]>? Errors)> AddAsync(
        string path,
        int userId,
        MarkerChange change,
        bool shared,
        CancellationToken cancellationToken = default
    )
    {
        var (files, errors) = await targets.IndexAsync([path], cancellationToken, Unindexable);
        if (files is not [var (_, fileId)])
            return (null, errors);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        int? owner = shared ? null : userId;
        var count = await db.VideoMarkers.CountAsync(m => m.FileId == fileId && m.UserId == owner, cancellationToken);
        if (count >= MaxPerVideo)
        {
            return (
                null,
                MarkTargets.Error("seconds", $"A video can have at most {MaxPerVideo} markers of each kind.")
            );
        }

        var marker = new VideoMarker
        {
            FileId = fileId,
            UserId = owner,
            Seconds = change.Seconds ?? 0,
            Label = change.Label,
            CreatedBy = userId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.VideoMarkers.Add(marker);
        await db.SaveChangesAsync(cancellationToken);
        return (marker, null);
    }

    /// <summary>The marker <paramref name="id"/> and the library path of its video; null when there is none.</summary>
    public async Task<(VideoMarker Marker, string Path)?> FindAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var found = await db
            .VideoMarkers.Where(m => m.Id == id)
            .Select(m => new { Marker = m, m.File!.FullName })
            .FirstOrDefaultAsync(cancellationToken);
        return found is not null && paths.ToRelative(found.FullName) is { } path ? (found.Marker, path) : null;
    }

    /// <summary>Moves or renames the marker <paramref name="id"/>: what <paramref name="change"/> gives.</summary>
    public async Task<VideoMarker?> ChangeAsync(int id, MarkerChange change, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.VideoMarkers.FindAsync([id], cancellationToken) is not { } marker)
            return null;
        if (change.Seconds is { } seconds)
            marker.Seconds = seconds;
        if (change.RenameTo)
            marker.Label = change.Label;
        await db.SaveChangesAsync(cancellationToken);
        return marker;
    }

    /// <summary>Removes the marker <paramref name="id"/>; false when there was none.</summary>
    public async Task<bool> RemoveAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.VideoMarkers.Where(m => m.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }
}
