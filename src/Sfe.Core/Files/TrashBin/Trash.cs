using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// The library's trash (agents/docs/features/trash.md): what is deleted goes to <c>trash/{guid}/{name}</c> in the work
/// folder (<see cref="TrashStorage"/>), with a <see cref="TrashEntry"/> keeping where it was, who deleted it, the tags
/// of its files (<see cref="TrashIndex"/>) and the folder rules and default tags of a folder
/// (<see cref="TrashFolderSettings"/>), all given back by a restore (<see cref="TrashRestorer"/>). Listed by
/// <see cref="TrashListing"/>, purged after <see cref="TrashOptions.RetentionDays"/> by <see cref="TrashPurge"/>. This
/// class deletes: to the trash, or for good. The routes check rights and folder rules; the callers hold the scan gate
/// (<see cref="ScanCoordinator.TryBeginOperation"/>).
/// </summary>
public sealed class Trash(
    IOptionsMonitor<SfeOptions> options,
    TrashStorage storage,
    TrashIndex index,
    TrashFolderSettings folderSettings,
    TrashPurge purge,
    DeletedPreviews previews,
    TrashChanges changes,
    ILogger<Trash> logger
)
{
    /// <summary>The trash's folder in the work folder.</summary>
    public const string FolderName = "trash";

    /// <summary>The most entries a page of the trash holds.</summary>
    public const int MaxPageSize = 200;

    /// <summary>The count of the sidebar's Trash link stops here (shown "99+").</summary>
    public const int CountCap = 99;

    /// <summary>
    /// The space deletes everything for good (<see cref="FileManagementOptions.DeletePermanently"/>).
    /// </summary>
    public bool AlwaysPermanent => options.CurrentValue.Files.DeletePermanently;

    /// <summary>
    /// Moves <paramref name="full"/> to the trash: its entry first (a crash then leaves an entry to purge, never a file
    /// lost), the disk, then the tags of its files and a folder's rules into the entry and its index rows out.
    /// </summary>
    /// <exception cref="IOException">The disk refused (in use, a folder with links on another drive...).</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not change it.</exception>
    internal async Task<int> MoveInAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var entry = await AddEntryAsync(full, relative, isFolder, actor, cancellationToken);
        var holder = storage.NewHolder(entry);
        try
        {
            MoveToHolder(full, holder, entry);
        }
        catch
        {
            await storage.TryForgetAsync(entry.Id, holder);
            throw;
        }

        // The disk has changed: what follows can't undo it.
        await TryKeepTagsAndForgetRowsAsync(entry.Id, full, relative);
        if (isFolder)
            await folderSettings.KeepAsync(entry.Id, relative);
        await changes.ItemGoneAsync(relative);

        changes.FolderChanged(full);
        changes.TellEntriesChanged();
        logger.LogInformation("{Account} deleted {Path} to the trash", actor.Name, relative);
        purge.PurgeWhenDue();
        return entry.Id;
    }

    /// <summary>
    /// Keeps a copy of the file <paramref name="full"/> in the trash as its previous version, before an editor saves
    /// over it (agents/docs/features/text-editor.md): the file stays where it is, with its tags, index row and
    /// previews. Restored, the copy comes back next to it (" (2)").
    /// </summary>
    /// <exception cref="IOException">The disk refused.</exception>
    /// <exception cref="UnauthorizedAccessException">The server's account may not read it or write to the
    /// trash.</exception>
    internal async Task<int> CopyInAsync(
        string full,
        string relative,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var entry = new TrashEntry
        {
            Path = relative,
            Name = Path.GetFileName(full),
            IsFolder = false,
            Size = new FileInfo(full).Length,
            DeletedAt = DateTime.UtcNow,
            DeletedById = actor.AccountId,
            DeletedBy = actor.Name,
            Location = storage.Location,
            Folder = Guid.NewGuid().ToString("N"),
            Kind = TrashEntryKind.PreviousVersion,
        };
        await storage.AddAsync(entry, cancellationToken);
        var holder = storage.NewHolder(entry);
        try
        {
            CopyToHolder(full, holder, entry);
        }
        catch
        {
            await storage.TryForgetAsync(entry.Id, holder);
            throw;
        }
        changes.TellEntriesChanged();
        logger.LogInformation("{Account} kept the previous version of {Path} in the trash", actor.Name, relative);
        purge.PurgeWhenDue();
        return entry.Id;
    }

    /// <summary>
    /// Deletes <paramref name="full"/> for good: the disk, then its index rows, folder rules, default tags and cached
    /// previews.
    /// </summary>
    internal async Task DeleteForGoodAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        // The files whose previews go with them, read before their rows go.
        var cached = await index.FilesOfAsync(full, isFolder, cancellationToken);
        FileTree.Delete(full);

        await TryForgetAsync(full, relative, isFolder);
        await changes.ItemGoneAsync(relative);
        previews.DeleteLater(cached);
        changes.FolderChanged(full);
        logger.LogInformation("{Account} deleted {Path} permanently", actor.Name, relative);
    }

    /// <summary>
    /// What SFE kept about something deleted for good forgotten: its index rows, a folder's rules and default tags;
    /// best effort (the next scan forgets the rows).
    /// </summary>
    private async Task TryForgetAsync(string full, string relative, bool isFolder)
    {
        try
        {
            await index.ForgetRowsAsync(full);
            if (isFolder)
                await folderSettings.ForgetAsync(relative);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "What SFE kept about {Path} could not all be forgotten: the next scan does",
                relative
            );
        }
    }

    /// <summary>The entry of what is moved to the trash, measured and saved before the disk changes.</summary>
    private async Task<TrashEntry> AddEntryAsync(
        string full,
        string relative,
        bool isFolder,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var (size, files) = await index.MeasureAsync(full, isFolder, cancellationToken);
        var entry = new TrashEntry
        {
            Path = relative,
            Name = Path.GetFileName(full),
            IsFolder = isFolder,
            Size = size,
            Files = files,
            DeletedAt = DateTime.UtcNow,
            DeletedById = actor.AccountId,
            DeletedBy = actor.Name,
            Location = storage.Location,
            Folder = Guid.NewGuid().ToString("N"),
        };
        await storage.AddAsync(entry, cancellationToken);
        return entry;
    }

    private static void MoveToHolder(string full, string holder, TrashEntry entry)
    {
        Directory.CreateDirectory(holder);
        FileTree.Move(full, Path.Combine(holder, entry.Name), entry.IsFolder);
    }

    private static void CopyToHolder(string full, string holder, TrashEntry entry)
    {
        Directory.CreateDirectory(holder);
        File.Copy(full, Path.Combine(holder, entry.Name));
    }

    /// <summary>The tags into the entry, the index rows out; best effort (the next scan forgets the rows).</summary>
    private async Task TryKeepTagsAndForgetRowsAsync(int entryId, string full, string relative)
    {
        try
        {
            await index.KeepTagsAndForgetRowsAsync(entryId, full, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "The index rows of {Path} could not be moved to the trash: the next scan forgets them",
                relative
            );
        }
    }
}
