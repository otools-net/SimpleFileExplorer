using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Removes one copy of a duplicate, after adding its tags and favourites (and its rating, when the copy kept has none)
/// to the copy kept: to the library's <see cref="Trash"/>, or for good when the space deletes permanently
/// (<see cref="FileManagementOptions.DeletePermanently"/>). The content must never be lost: the copies are compared
/// byte for byte (the fingerprint only covers the first megabyte), and two paths leading to the same file (folder
/// links) are refused. A similar picture (<see cref="RemoveSimilarAsync"/>) is removed the same way, without the byte
/// comparison: the picture kept looks alike, its bytes differ.
/// </summary>
public sealed class DuplicateRemover(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    DirectoryIndexer indexer,
    TagService tags,
    Trash trash,
    ScanCoordinator scans,
    IOptionsMonitor<SfeOptions> options,
    ILogger<DuplicateRemover> logger
)
{
    /// <summary>Removing copies is on (<c>FileTracking:Duplicates:AllowRemove</c>).</summary>
    public bool IsEnabled => options.CurrentValue.FileTracking.Duplicates.AllowRemove;

    /// <param name="relativePath">The copy to delete.</param>
    /// <param name="relativeKeep">An identical copy, kept: it gets the tags and favourites of the deleted one, and its
    /// rating when it has none.</param>
    /// <param name="actor">Who removes it: the trash entry is theirs.</param>
    /// <param name="cancellationToken">Stops the removal.</param>
    public Task<DuplicateRemoval> RemoveAsync(
        string? relativePath,
        string? relativeKeep,
        FileActor actor,
        CancellationToken cancellationToken = default
    ) => RemoveAsync(relativePath, relativeKeep, actor, sameBytes: true, cancellationToken);

    /// <summary>
    /// Removes a picture that looks like <paramref name="relativeKeep"/> (the caller checked that a comparison of
    /// similar pictures grouped them): as <see cref="RemoveAsync(string?, string?, FileActor, CancellationToken)"/>,
    /// without comparing their bytes.
    /// </summary>
    /// <param name="relativePath">The picture to delete.</param>
    /// <param name="relativeKeep">The picture kept: it gets the tags and favourites of the deleted one, and its
    /// rating when it has none.</param>
    /// <param name="actor">Who removes it: the trash entry is theirs.</param>
    /// <param name="cancellationToken">Stops the removal.</param>
    public Task<DuplicateRemoval> RemoveSimilarAsync(
        string? relativePath,
        string? relativeKeep,
        FileActor actor,
        CancellationToken cancellationToken = default
    ) => RemoveAsync(relativePath, relativeKeep, actor, sameBytes: false, cancellationToken);

    /// <param name="relativePath">The file to delete.</param>
    /// <param name="relativeKeep">The file kept.</param>
    /// <param name="actor">Who removes it.</param>
    /// <param name="sameBytes">The two files must hold the same bytes (duplicates).</param>
    /// <param name="cancellationToken">Stops the removal.</param>
    private async Task<DuplicateRemoval> RemoveAsync(
        string? relativePath,
        string? relativeKeep,
        FileActor actor,
        bool sameBytes,
        CancellationToken cancellationToken
    )
    {
        if (!IsEnabled)
        {
            return DuplicateRemoval.Fail(
                DuplicateRemovalStatus.Disabled,
                "Removing duplicates is turned off (Administration › Duplicates & moves › Settings)."
            );
        }

        if (!paths.TryResolve(relativePath, out var remove) || !File.Exists(remove))
            return NotAFile(relativePath, "path");
        if (!paths.TryResolve(relativeKeep, out var keep) || !File.Exists(keep))
            return NotAFile(relativeKeep, "keep");
        if (await RefuseOtherContentAsync(remove, keep, sameBytes, cancellationToken) is { } refused)
            return refused;

        using var operation = scans.TryBeginOperation(remove);
        if (operation is null)
        {
            return DuplicateRemoval.Fail(
                DuplicateRemovalStatus.Failed,
                "A scan is running over its folder: try again when it has finished."
            );
        }

        var ids = await indexer.IndexFilesAsync([remove, keep], cancellationToken);
        if (!ids.TryGetValue(keep, out var keepId))
        {
            return DuplicateRemoval.Fail(
                DuplicateRemovalStatus.Invalid,
                $"“{relativeKeep}” cannot be indexed (ignored, or its path is too long), so it cannot take the tags.",
                "keep"
            );
        }

        // Tags first: if the delete then fails, both copies have them, which loses nothing.
        if (ids.TryGetValue(remove, out var removeId))
            await GiveTagsAsync(removeId, keepId, cancellationToken);
        return await DeleteAsync(relativePath, remove, keep, actor, cancellationToken);
    }

    private static DuplicateRemoval NotAFile(string? relativePath, string field) =>
        DuplicateRemoval.Fail(DuplicateRemovalStatus.Invalid, $"“{relativePath}” is not a file of the library.", field);

    /// <summary>
    /// Refuses two paths of one file (a folder link, a hard link) and files whose content differs: the copy kept
    /// must hold the same bytes (when <paramref name="sameBytes"/>).
    /// </summary>
    /// <returns>null when <paramref name="remove"/> may go.</returns>
    private static async Task<DuplicateRemoval?> RefuseOtherContentAsync(
        string remove,
        string keep,
        bool sameBytes,
        CancellationToken cancellationToken
    )
    {
        try
        {
            if (LibraryPaths.PathComparer.Equals(remove, keep) || FileIdentity.SameFile(remove, keep))
            {
                return DuplicateRemoval.Fail(
                    DuplicateRemovalStatus.Invalid,
                    "Both paths lead to the same file (through a folder link): deleting one would delete the only "
                        + "copy.",
                    "keep"
                );
            }

            if (sameBytes && !await FileIdentity.SameContentAsync(remove, keep, cancellationToken))
            {
                return DuplicateRemoval.Fail(
                    DuplicateRemovalStatus.Invalid,
                    "The files are not identical: their content differs past the part the fingerprint covers. "
                        + "Nothing was deleted.",
                    "keep"
                );
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DuplicateRemoval.Fail(
                DuplicateRemovalStatus.Failed,
                $"The files could not be compared: {ex.Message}"
            );
        }
    }

    /// <summary>
    /// Gives the copy kept the tags, favourites and collections of the one removed that it lacks (each account's
    /// favourites joined; in a collection, the place of the copy removed),
    /// and its rating and description when the copy kept has none (those someone gave the copy kept stay).
    /// </summary>
    private async Task GiveTagsAsync(int removeId, int keepId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var moved = await db
            .FileTags.Where(l => l.FileId == removeId)
            .Select(l => l.TagId)
            .ToListAsync(cancellationToken);
        var existing = await db
            .FileTags.Where(l => l.FileId == keepId)
            .Select(l => l.TagId)
            .ToListAsync(cancellationToken);
        foreach (var tagId in moved.Except(existing))
            db.FileTags.Add(new FileTag { FileId = keepId, TagId = tagId });
        await db.SaveChangesAsync(cancellationToken);
        var userIds = await db
            .FileMarks.Where(m => m.FileId == removeId)
            .Select(m => m.UserId)
            .ToListAsync(cancellationToken);
        await FavouriteRows.GiveAsync(db, keepId, userIds, cancellationToken);
        var places = await db
            .CollectionItems.Where(i => i.FileId == removeId)
            .Select(i => new { i.CollectionId, i.Position })
            .ToListAsync(cancellationToken);
        await CollectionRows.GiveAsync(
            db,
            keepId,
            [.. places.Select(p => (p.CollectionId, p.Position))],
            cancellationToken
        );
        await FileNoteRows.GiveFromFileAsync(db, removeId, keepId, cancellationToken);

        var rating = await db
            .Files.Where(f => f.Id == removeId)
            .Select(f => f.Rating)
            .FirstOrDefaultAsync(cancellationToken);
        if (rating is not null)
        {
            await db
                .Files.Where(f => f.Id == keepId && f.Rating == null)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, rating), cancellationToken);
        }
    }

    /// <summary>
    /// Moves <paramref name="remove"/> to the trash, or deletes it for good when the space deletes permanently.
    /// </summary>
    private async Task<DuplicateRemoval> DeleteAsync(
        string? relativePath,
        string remove,
        string keep,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        // The trash then takes its index row (not kept as a missing file: its tags are on the copy kept) and keeps its
        // tags with it for a restore.
        var relative = paths.ToRelative(remove)!; // resolved in the library above
        int? trashId = null;
        try
        {
            if (trash.AlwaysPermanent)
                await trash.DeleteForGoodAsync(remove, relative, isFolder: false, actor, cancellationToken);
            else
                trashId = await trash.MoveInAsync(remove, relative, isFolder: false, actor, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            tags.InvalidateFileCounts();
            return DuplicateRemoval.Fail(
                DuplicateRemovalStatus.Failed,
                $"“{relativePath}” could not be {(trash.AlwaysPermanent ? "deleted" : "moved to the trash")}: "
                    + $"{ex.Message}"
            );
        }
        logger.LogInformation(
            "Removed copy {Removed} ({Where}), kept {Kept}",
            remove,
            trashId is null ? "deleted" : "to the trash",
            keep
        );

        var kept = await tags.GetFileTagsAsync(paths.ToRelative(keep), cancellationToken);
        return new DuplicateRemoval(DuplicateRemovalStatus.Removed, Kept: kept, TrashId: trashId);
    }
}
