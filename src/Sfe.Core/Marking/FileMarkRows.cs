using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Marking;

/// <summary>Writes an account's marks of indexed files: one row per file it marked, none when nothing is left.</summary>
internal static class FileMarkRows
{
    /// <summary>
    /// Applies <paramref name="favourite"/> and <paramref name="rating"/> (null: unchanged, rating 0: none) to the
    /// account's rows of <paramref name="fileIds"/>, and returns them as they are now, by file id.
    /// </summary>
    public static async Task<Dictionary<int, FileMark>> ApplyAsync(
        SfeDbContext db,
        int userId,
        IReadOnlyCollection<int> fileIds,
        bool? favourite,
        int? rating,
        CancellationToken cancellationToken
    )
    {
        var rows = await db
            .FileMarks.Where(m => m.UserId == userId && fileIds.Contains(m.FileId))
            .ToDictionaryAsync(m => m.FileId, cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var fileId in fileIds)
        {
            if (!rows.TryGetValue(fileId, out var row))
            {
                row = new FileMark { FileId = fileId, UserId = userId };
                rows[fileId] = row;
                db.FileMarks.Add(row);
            }

            row.Favourite = favourite ?? row.Favourite;
            row.Rating =
                rating is null ? row.Rating
                : rating > 0 ? rating
                : null;
            row.UpdatedAt = now;
            if (!row.Favourite && row.Rating is null)
                db.FileMarks.Remove(row);
        }

        await db.SaveChangesAsync(cancellationToken);
        return rows;
    }
}
