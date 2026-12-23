using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.MovedPaths;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// The moves of the library's file jobs (<see cref="FileJobs"/>): an item moved on the disk, what SFE knows by its
/// path moved with it (<see cref="PathMoves"/>, folder rules), and a merged folder removed once a move emptied it.
/// </summary>
public sealed class JobMoves(
    ScanCoordinator scans,
    PathMoves moves,
    TenantBinding tenant,
    ILogger<FileJobs> logger,
    FolderRuleService rules,
    SpaceQuotas quotas
)
{
    internal async Task<FileJobItem> MoveAsync(JobRun job, JobItem item, CancellationToken cancellationToken)
    {
        using var hold = scans.TryBeginOperation(item.Source, item.Destination);
        if (hold is null)
            return LibraryClashes.ScanRunning(item.Path);

        var (arriving, full) = await QuotaCheckAsync(item, cancellationToken);
        if (full is not null)
            return JobCopies.OverQuota(item, full);
        var (ruleMove, refusal) = await BeginRuleMoveAsync(job, item, cancellationToken);
        if (refusal is not null)
            return refusal;

        await using (ruleMove)
        {
            try
            {
                // To another drive the system copies: the bytes written show in the panel meanwhile.
                using var moved = new MovedBytes(job, item.Source);
                FileTree.Move(item.Source, item.Destination, item.IsFolder, moved.Copied);
                moved.Finished();
            }
            catch
            {
                if (ruleMove is not null)
                    await ruleMove.AbortAsync(CancellationToken.None);
                throw;
            }
            quotas.Wrote(item.Destination, arriving);
            // The disk has changed: what follows is not stopped by a cancel.
            await moves.MoveAsync(item.Source, item.Destination, item.IsFolder, CancellationToken.None);
            if (ruleMove is not null)
                await ruleMove.CompleteAsync(CancellationToken.None);
        }
        logger.LogInformation(
            "{Account} moved {Path} to {Target}",
            job.Actor.Name,
            item.SourcePath,
            item.DestinationPath
        );
        return new FileJobItem(item.Path, item.DestinationPath, FileOperationStatus.Done);
    }

    /// <summary>
    /// What the move brings into a home folder with a storage limit (agents/docs/features/quotas.md), and whether it
    /// is refused: measured only when it enters a limited home folder that doesn't already hold it.
    /// </summary>
    private async Task<(long Arriving, QuotaRefusal? Refusal)> QuotaCheckAsync(
        JobItem item,
        CancellationToken cancellationToken
    )
    {
        if (await quotas.RoomAtAsync(item.Destination, cancellationToken) is not { } room)
            return (0, null);
        if (FolderPolicy.IsSameOrBelow(item.SourcePath, room.Room.Home))
            return (0, null);
        var size = JobPaths.SizeOf(item.Source);
        return (size, await quotas.RefusalAsync(item.Destination, size, null, cancellationToken));
    }

    /// <summary>
    /// The move of a folder's rules begun (none for a file, nor outside a library); refused when rules are set for a
    /// folder of its name where it goes.
    /// </summary>
    private async Task<(FolderRuleMove? Move, FileJobItem? Refusal)> BeginRuleMoveAsync(
        JobRun job,
        JobItem item,
        CancellationToken cancellationToken
    )
    {
        if (!item.IsFolder || tenant.TenantId is not { } tenantId)
            return (null, null);
        var begun = await rules.BeginMoveAsync(
            tenantId,
            new FolderMove(item.SourcePath, item.DestinationPath),
            job.Request.KeepAccess,
            job.Actor.AccountId,
            cancellationToken
        );
        if (begun.Status == AccessStatus.Ok)
            return (begun.Value, null);

        return (
            null,
            new FileJobItem(
                item.Path,
                null,
                FileOperationStatus.Conflict,
                begun.Problem is not null
                    ? $"“{JobPaths.Base(item.DestinationPath)}” can't go there: folder rules are set for a folder of "
                        + $"that name. An administrator can remove them or point them elsewhere."
                    : begun.Errors?.Values.SelectMany(e => e).FirstOrDefault()
            )
        );
    }

    /// <summary>
    /// The folder a move merged goes when nothing is left in it: its index row, its own folder rules and default tags
    /// with it (what it held took what SFE knew of each). One still holding what was left out stays.
    /// </summary>
    internal async Task RemoveEmptiedAsync(JobRun job, MergedFolder folder)
    {
        using var hold = scans.TryBeginOperation(folder.Source);
        try
        {
            if (hold is null || Directory.EnumerateFileSystemEntries(folder.Source).Any())
                return;
            Directory.Delete(folder.Source);
            if (tenant.TenantId is { } tenantId)
                await rules.TakeTreeAsync(tenantId, folder.SourcePath, CancellationToken.None);
            await moves.ForgetMergedAsync(folder.Source, CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "{Account} merged {Path}, which stays: it could not be removed",
                job.Actor.Name,
                folder.SourcePath
            );
        }
    }
}
