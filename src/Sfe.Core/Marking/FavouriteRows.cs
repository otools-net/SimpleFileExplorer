using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>Writes an account's favourites of indexed files: one row per favourite, none otherwise.</summary>
internal static class FavouriteRows
{
    /// <summary>Adds <paramref name="fileIds"/> to the account's favourites, or takes them out.</summary>
    public static async Task ApplyAsync(
        SfeDbContext db,
        int userId,
        IReadOnlyCollection<int> fileIds,
        bool favourite,
        CancellationToken cancellationToken
    )
    {
        var rows = db.FileMarks.Where(m => m.UserId == userId && fileIds.Contains(m.FileId));
        if (!favourite)
        {
            await rows.ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var existing = (await rows.Select(m => m.FileId).ToListAsync(cancellationToken)).ToHashSet();
        var now = DateTime.UtcNow;
        foreach (var fileId in fileIds.Where(id => !existing.Contains(id)))
        {
            db.FileMarks.Add(
                new FileMark
                {
                    FileId = fileId,
                    UserId = userId,
                    UpdatedAt = now,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Makes <paramref name="fileId"/> a favourite of each of <paramref name="userIds"/> that doesn't have it yet (a
    /// relinked missing file, a restored one, the copy kept of a duplicate). Written within the caller's transaction,
    /// if any.
    /// </summary>
    public static async Task GiveAsync(
        SfeDbContext db,
        int fileId,
        IReadOnlyCollection<int> userIds,
        CancellationToken cancellationToken
    )
    {
        if (userIds.Count == 0)
            return;
        var existing = (
            await db.FileMarks.Where(m => m.FileId == fileId).Select(m => m.UserId).ToListAsync(cancellationToken)
        ).ToHashSet();
        var now = DateTime.UtcNow;
        foreach (var userId in userIds.Distinct().Where(id => !existing.Contains(id)))
        {
            db.FileMarks.Add(
                new FileMark
                {
                    FileId = fileId,
                    UserId = userId,
                    UpdatedAt = now,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
