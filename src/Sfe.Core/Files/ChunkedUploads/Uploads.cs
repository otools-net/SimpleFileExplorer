using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>
/// Resumable uploads (agents/docs/features/uploads.md): a start answers an id, chunks are appended at the offset the
/// server has (<see cref="UploadChunks"/>), and the finish moves the file into the library, asking about a name taken
/// (<see cref="UploadFinisher"/>). Unfinished uploads live in the
/// work folder (<c>uploads/{id}.part</c> and its <c>{id}.json</c>), so they survive restarts and the uploader's reload;
/// those idle longer than <c>Files:Uploads:KeepUnfinishedHours</c> are removed.
/// </summary>
public sealed class Uploads(
    LibraryPaths paths,
    UploadRecords records,
    UploadPlaces places,
    SpaceQuotas quotas,
    IOptionsMonitor<SfeOptions> options,
    ILogger<Uploads> logger
)
{
    /// <summary>The uploads' folder in the work folder.</summary>
    public const string FolderName = UploadRecords.FolderName;

    /// <summary>
    /// The largest chunk one request may carry (under Kestrel's 30 MB and most proxies' limits once lowered).
    /// </summary>
    public const int MaxChunkBytes = 16 * 1024 * 1024;

    /// <summary>Unfinished uploads one person may have at once.</summary>
    public const int MaxPerOwner = 200;

    /// <summary>Folders a folder upload may name on the way to its file.</summary>
    public const int MaxDepth = UploadPlaces.MaxDepth;

    private static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(10);

    private DateTimeOffset _lastSweep;

    private FileManagementOptions Settings => options.CurrentValue.Files;

    /// <summary>
    /// Checks and starts an upload; nothing is written but its record. <paramref name="shareId"/>: the drop link a
    /// guest sends it through.
    /// </summary>
    public async Task<UploadChunkResult> StartAsync(
        UploadStart start,
        FileActor actor,
        IUploadAccess access,
        CancellationToken cancellationToken = default,
        long? shareId = null
    )
    {
        Sweep();
        if (await places.CheckAsync(start.Target, start.Name, access) is { Error: { } error })
            return new UploadChunkResult(error.Status, null, error.Message);
        if (SizeRefusal(start) is { } sizeRefused)
            return sizeRefused;
        if (!paths.TryResolve(start.Target, out var targetFull))
            return new UploadChunkResult(FileOperationStatus.NotFound, null, "The folder was not found.");
        if (RoomOrCountRefusal(start, targetFull, actor) is { } refused)
            return refused;

        // Checked and recorded under one hold: two uploads at once can't both take the last room of a home folder.
        using var hold = await quotas.HoldAsync(cancellationToken);
        if (
            await quotas.RefusalAsync(TargetFolder(targetFull, start.Name!), start.Size, null, cancellationToken) is
            { } full
        )
        {
            return new UploadChunkResult(
                FileOperationStatus.Failed,
                null,
                full.Message($"“{Base(start.Name!)}”"),
                OverQuota: true
            );
        }
        var now = DateTimeOffset.UtcNow;
        var upload = new UploadInfo(
            Guid.NewGuid().ToString("N"),
            paths.ToRelative(targetFull)!,
            Clean(start.Name!),
            start.Size,
            0,
            start.Modified,
            actor.AccountId,
            actor.Name,
            now,
            now,
            shareId
        );
        await using (File.Create(PartPath(upload.Id))) { }
        records.Save(upload);
        logger.LogInformation(
            "{Account} started uploading {Name} ({Size} bytes) to {Target}",
            actor.Name,
            upload.Name,
            upload.Size,
            Display(upload.Target)
        );
        return new UploadChunkResult(FileOperationStatus.Done, upload);
    }

    /// <summary>
    /// The unfinished uploads of <paramref name="ownerId"/> (guests' uploads through links never), oldest first;
    /// everyone's with <paramref name="all"/>.
    /// </summary>
    public IReadOnlyList<UploadInfo> List(int? ownerId, bool all = false)
    {
        Sweep();
        return
        [
            .. records
                .All()
                .Values.Where(u => all || (u.OwnerId == ownerId && u.ShareId is null))
                .OrderBy(u => u.Started),
        ];
    }

    /// <summary>The unfinished uploads guests send through the link <paramref name="shareId"/>.</summary>
    public IReadOnlyList<UploadInfo> OfShare(long shareId)
    {
        Sweep();
        return [.. records.All().Values.Where(u => u.ShareId == shareId)];
    }

    /// <summary>The unfinished upload <paramref name="id"/>; null when there is none.</summary>
    public UploadInfo? Find(string? id) => records.Find(id);

    /// <summary>Removes an unfinished upload and what it received.</summary>
    public bool Cancel(string id, FileActor actor)
    {
        if (Find(id) is not { } upload)
            return false;
        records.Remove(upload);
        logger.LogInformation(
            "{Account} cancelled the upload of {Name} to {Target}",
            actor.Name,
            upload.Name,
            Display(upload.Target)
        );
        return true;
    }

    /// <summary>
    /// Removes the uploads idle for longer than <c>Files:Uploads:KeepUnfinishedHours</c> (at <paramref name="now"/>);
    /// how many. An upload busy with a chunk or a finish is left alone (its sender came back).
    /// </summary>
    public int RemoveAbandoned(DateTimeOffset? now = null)
    {
        var limit =
            (now ?? DateTimeOffset.UtcNow) - TimeSpan.FromHours(Math.Max(1, Settings.Uploads.KeepUnfinishedHours));
        var removed = 0;
        foreach (var idle in records.All().Values.Where(u => u.LastActivity < limit).ToList())
        {
            var gate = records.GateOf(idle.Id);
            if (!gate.Wait(0))
                continue;
            try
            {
                // Read again under the gate: a chunk may have come since the list was made.
                if (Find(idle.Id) is { } upload && upload.LastActivity < limit)
                {
                    records.Remove(upload);
                    removed++;
                }
            }
            finally
            {
                gate.Release();
            }
        }
        if (removed > 0)
        {
            logger.LogInformation(
                "Removed {Count} uploads not finished for {Hours} hours",
                removed,
                Settings.Uploads.KeepUnfinishedHours
            );
        }

        return removed;
    }

    /// <summary>Why <paramref name="start"/>'s size is refused: not a size, or over the largest allowed.</summary>
    private UploadChunkResult? SizeRefusal(UploadStart start)
    {
        if (start.Size < 0)
            return new UploadChunkResult(FileOperationStatus.Invalid, null, "The size is not valid.");
        var max = Settings.Uploads.MaxFileSizeMegabytes;
        if (max <= 0 || start.Size <= max * 1024L * 1024)
            return null;
        return new UploadChunkResult(
            FileOperationStatus.Invalid,
            null,
            $"“{Base(start.Name!)}” is larger than the {max:N0} MB a file may have here."
        );
    }

    /// <summary>Why an upload can't start: too little free space, or too many unfinished uploads.</summary>
    private UploadChunkResult? RoomOrCountRefusal(UploadStart start, string targetFull, FileActor actor)
    {
        if (!HasRoom(records.Folder, start.Size) || !HasRoom(targetFull, start.Size))
        {
            return new UploadChunkResult(
                FileOperationStatus.Failed,
                null,
                $"“{Base(start.Name!)}” can't be uploaded: the drive would keep less than "
                    + $"{Margin / 1024 / 1024:N0} MB free."
            );
        }

        if (records.All().Values.Count(u => u.OwnerId == actor.AccountId) < MaxPerOwner)
            return null;
        return new UploadChunkResult(
            FileOperationStatus.Conflict,
            null,
            $"You have {MaxPerOwner} unfinished uploads: finish or cancel some first."
        );
    }

    /// <summary>Removes abandoned uploads, at most every few minutes (when uploads are started or listed).</summary>
    private void Sweep()
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastSweep < SweepEvery)
            return;
        _lastSweep = now;
        RemoveAbandoned();
    }

    /// <summary>The folder the file lands in: the target, or a folder of a folder upload below it.</summary>
    private static string TargetFolder(string targetFull, string name)
    {
        var folders = Clean(name).Split('/')[..^1];
        return folders.Length == 0 ? targetFull : Path.Join([targetFull, .. folders]);
    }

    private long Margin => Math.Max(0, Settings.MinimumFreeSpaceMegabytes) * 1024L * 1024;

    private string PartPath(string id) => records.PartPath(id);

    // The part grows in the work folder, then moves to its target folder: each may be on another volume.
    private bool HasRoom(string folder, long size) =>
        DiskSpace.FreeBytes(folder) is not { } free || free - size >= Margin;

    private static string Clean(string name) => string.Join('/', name.Replace('\\', '/').Split('/'));

    internal static string Base(string name) => name.Replace('\\', '/').Split('/')[^1];

    internal static string Join(string folder, string name) => folder.Length == 0 ? name : $"{folder}/{name}";

    private string Display(string relative) => relative.Length == 0 ? paths.RootName : relative;
}
