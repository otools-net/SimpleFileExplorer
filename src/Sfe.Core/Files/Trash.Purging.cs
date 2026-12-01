using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>Purging: one entry for good, and the task purging what stayed longer than the retention.</summary>
public sealed partial class Trash
{
    /// <summary>Deletes an entry for good: its file or folder in the trash, the previews it had, its row.</summary>
    /// <returns>false when it was not in the trash any more.</returns>
    public async Task<bool> PurgeAsync(int id, FileActor? actor, CancellationToken cancellationToken = default)
    {
        TrashEntry? entry;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
            entry = await db.TrashEntries.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (entry is null)
            return false;

        var stored = StoragePath(entry);
        // The previews were kept by the original paths (a previous version's are the live file's: they stay).
        if (entry.Kind != TrashEntryKind.PreviousVersion && paths.TryResolve(entry.Path, out var original))
        {
            DeleteCachesLater(
                entry.IsFolder
                    ? [.. FileTree.Files(stored).Select(file => original + file[stored.Length..])]
                    : [original]
            );
        }

        if (File.Exists(stored) || Directory.Exists(stored))
            FileTree.Delete(stored);
        TryDeleteHolder(entry);
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
            await db.TrashEntries.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);
        TellEntriesChanged();
        if (actor is not null)
            logger.LogInformation("{Account} deleted {Path} from the trash for good", actor.Name, entry.Path);
        return true;
    }

    public TrashPurgeStatus PurgeStatus
    {
        get
        {
            lock (_gate)
                return new TrashPurgeStatus(_state, _purged, _started);
        }
    }

    /// <summary>Starts deleting for good what has been in the trash longer than <see cref="RetentionDays"/>.</summary>
    /// <returns>false when it runs already.</returns>
    public bool TryStartPurge(TaskTrigger trigger = TaskTrigger.Manual, int? scheduleId = null)
    {
        lock (_gate)
        {
            if (_state == TrashPurgeState.Running)
                return false;
            _state = TrashPurgeState.Running;
            _purged = 0;
            _started = DateTimeOffset.Now;
            _current?.Dispose();
            _current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            var token = _current.Token;
            Completion = Task.Run(() => PurgeExpiredAsync(trigger, scheduleId, token), CancellationToken.None);
            return true;
        }
    }

    public bool CancelPurge()
    {
        lock (_gate)
        {
            if (_state != TrashPurgeState.Running)
                return false;
            _current?.Cancel();
            return true;
        }
    }

    private async Task PurgeExpiredAsync(TaskTrigger trigger, int? scheduleId, CancellationToken cancellationToken)
    {
        // From here on, what the purge logs goes into the run's log.
        var run = history.Begin(BackgroundTaskKind.TrashPurge, null, trigger, scheduleId);
        var outcome = TaskOutcome.Completed;
        string? summary;
        var days = RetentionDays;
        try
        {
            summary = await PurgeOlderThanAsync(days, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            outcome = TaskOutcome.Cancelled;
            summary = $"{_purged:N0} deleted for good before it was stopped";
        }
        catch (Exception ex)
        {
            outcome = TaskOutcome.Failed;
            summary = ex.Message;
            logger.LogError(ex, "Trash purge failed");
        }
        lock (_gate)
            _state = TrashPurgeState.Idle;
        await run.CompleteAsync(outcome, summary);
    }

    /// <summary>The entries in the trash for more than <paramref name="days"/> purged: what the run says.</summary>
    private async Task<string> PurgeOlderThanAsync(int days, CancellationToken cancellationToken)
    {
        if (days == 0)
            return "Nothing purged: the trash keeps everything until it is emptied.";

        var expired = await ExpiredAsync(days, cancellationToken);
        var failed = 0;
        foreach (var id in expired)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await TryPurgeExpiredAsync(id, cancellationToken))
                failed++;
        }
        var summary =
            $"{_purged:N0} deleted for good after {days} days in the trash"
            + (failed > 0 ? $", {failed:N0} could not be" : string.Empty);
        if (_purged > 0)
            logger.LogInformation("Trash purge: {Summary}", summary);
        return summary;
    }

    /// <summary>The ids of the entries deleted more than <paramref name="days"/> ago, oldest first.</summary>
    private async Task<List<int>> ExpiredAsync(int days, CancellationToken cancellationToken)
    {
        var limit = DateTime.UtcNow.AddDays(-days);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .TrashEntries.Where(t => t.DeletedAt < limit)
            .OrderBy(t => t.Id)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>One expired entry purged and counted; false when the disk refused (logged).</summary>
    private async Task<bool> TryPurgeExpiredAsync(int id, CancellationToken cancellationToken)
    {
        bool purged;
        try
        {
            purged = await PurgeAsync(id, null, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not purge trash entry {Id}", id);
            return false;
        }

        if (purged)
        {
            lock (_gate)
                _purged++;
        }
        return true;
    }

    /// <summary>The purge starts by itself when the trash is used and it hasn't run for a while.</summary>
    private void PurgeWhenDue()
    {
        if (RetentionDays == 0)
            return;
        lock (_gate)
        {
            if (_lastAutomatic is { } last && DateTimeOffset.Now - last < AutomaticPurgeInterval)
                return;
            _lastAutomatic = DateTimeOffset.Now;
        }
        TryStartPurge(TaskTrigger.Automatic);
    }
}
