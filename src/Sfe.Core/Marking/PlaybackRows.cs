using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>Writes of <see cref="PlaybackState"/> rows that name several files at once.</summary>
internal static class PlaybackRows
{
    /// <summary>
    /// Marks <paramref name="fileIds"/> as watched for the account (from the start: nothing to go on from), or deletes
    /// their rows. Returns the rows kept, by file id.
    /// </summary>
    public static async Task<Dictionary<int, PlaybackState>> SetWatchedAsync(
        SfeDbContext db,
        int userId,
        IReadOnlyCollection<int> fileIds,
        bool watched,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var rows = db.PlaybackStates.Where(p => p.UserId == userId && fileIds.Contains(p.FileId));
        if (!watched)
        {
            await rows.ExecuteDeleteAsync(cancellationToken);
            return [];
        }

        var existing = await rows.ToDictionaryAsync(p => p.FileId, cancellationToken);
        foreach (var fileId in fileIds)
        {
            if (!existing.TryGetValue(fileId, out var row))
            {
                row = new PlaybackState { FileId = fileId, UserId = userId };
                db.PlaybackStates.Add(row);
                existing[fileId] = row;
            }
            row.Position = 0;
            row.Place = null;
            row.Finished = true;
            row.UpdatedAt = now;
        }
        await db.SaveChangesAsync(cancellationToken);
        return existing;
    }
}
