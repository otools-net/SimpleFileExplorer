using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Removes files from the index, keeping those with tags, a rating, favourites, collections or a description as
/// <see cref="MissingFile"/>s first so that these can follow them to where they turn up (<see cref="RelinkService"/>).
/// Static, for the indexer: the relink service depends on the tag service, which depends on the indexer.
/// </summary>
internal static class MissingFileRecorder
{
    /// <summary>The files with something that follows them when they turn up elsewhere.</summary>
    internal static readonly Expression<Func<FileEntry, bool>> HasWhatFollows = f =>
        f.TagLinks.Any() || f.Rating != null || f.Marks.Any() || f.CollectionItems.Any() || f.Note != null;

    /// <summary>
    /// Deletes <paramref name="delete"/> (files, or folders whose files go with them through cascade), after recording
    /// those among <paramref name="files"/> with tags, a rating or favourites as missing when <paramref
    /// name="remember"/> is set.
    /// </summary>
    /// <returns>Rows deleted by <paramref name="delete"/>.</returns>
    /// <remarks>
    /// One transaction: a crash in between would otherwise leave the files indexed and already recorded, and the next
    /// scan would record them a second time.
    /// </remarks>
    public static async Task<int> DeleteAsync(
        SfeDbContext db,
        IQueryable<FileEntry> files,
        Func<CancellationToken, Task<int>> delete,
        bool remember,
        CancellationToken cancellationToken
    )
    {
        if (!remember)
            return await delete(cancellationToken);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await RecordAsync(db, files, cancellationToken);
                var deleted = await delete(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return deleted;
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        });
    }

    private static async Task RecordAsync(
        SfeDbContext db,
        IQueryable<FileEntry> files,
        CancellationToken cancellationToken
    )
    {
        var tagged = await files
            .Where(HasWhatFollows)
            .Select(f => new
            {
                f.FullName,
                f.Name,
                f.Extension,
                f.Size,
                f.Sha1,
                f.LastWriteTime,
                f.RegisterTime,
                f.Rating,
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
                UserIds = f.Marks.Select(m => m.UserId).ToList(),
                Places = f.CollectionItems.Select(i => new { i.CollectionId, i.Position }).ToList(),
                Note = f.Note == null
                    ? null
                    : new MissingFileNote
                    {
                        Text = f.Note.Text,
                        AuthorId = f.Note.AuthorId,
                        UpdatedAt = f.Note.UpdatedAt,
                    },
            })
            .ToListAsync(cancellationToken);
        if (tagged.Count == 0)
            return;

        var now = DateTime.Now;
        foreach (var file in tagged)
        {
            db.MissingFiles.Add(
                new MissingFile
                {
                    FullName = file.FullName,
                    Name = file.Name,
                    Extension = file.Extension,
                    Size = file.Size,
                    Sha1 = file.Sha1,
                    LastWriteTime = file.LastWriteTime,
                    RegisterTime = file.RegisterTime,
                    MissingSince = now,
                    Rating = file.Rating,
                    TagLinks = file.TagIds.Select(id => new MissingFileTag { TagId = id }).ToList(),
                    Favourites = file.UserIds.Select(id => new MissingFileFavourite { UserId = id }).ToList(),
                    CollectionItems = file
                        .Places.Select(p => new MissingFileCollectionItem
                        {
                            CollectionId = p.CollectionId,
                            Position = p.Position,
                        })
                        .ToList(),
                    Note = file.Note,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
