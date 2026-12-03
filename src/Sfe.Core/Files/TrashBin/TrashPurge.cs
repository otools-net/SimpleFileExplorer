using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.FileHandling;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>
/// Deleting trash entries for good: one at a time (the trash page, a previous version), and the background task
/// purging what stayed longer than <see cref="TrashOptions.RetentionDays"/> (run by itself when the trash is used).
/// </summary>
public sealed class TrashPurge(
    LibraryPaths paths,
    TaskHistory history,
    IOptionsMonitor<SfeOptions> options,
    TrashStorage storage,
    DeletedPreviews previews,
    TrashChanges changes,
    ILogger<Trash> logger
) : IDisposable
{
    /// <summary>The purge runs by itself when the trash is used, at most this often.</summary>
    private static readonly TimeSpan AutomaticPurgeInterval = TimeSpan.FromHours(12);

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private TrashPurgeState _state = TrashPurgeState.Idle;
    private int _purged;
    private DateTimeOffset? _started;
    private DateTimeOffset? _lastAutomatic;

    /// <summary>The purge running; for tests.</summary>
    internal Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>The days an entry stays in the trash before the purge deletes it; 0: until it is emptied.</summary>
    public int RetentionDays => Math.Max(0, options.CurrentValue.Files.Trash.RetentionDays);

    /// <summary>Whether the purge runs, since when, and how many entries it deleted.</summary>
    public TrashPurgeStatus PurgeStatus
    {
        get
        {
            lock (_gate)
                return new TrashPurgeStatus(_state, _purged, _started);
        }
    }

    /// <summary>Deletes an entry for good: its file or folder in the trash, the previews it had, its row.</summary>
    /// <returns>false when it was not in the trash any more.</returns>
    public async Task<bool> PurgeAsync(int id, FileActor? actor, CancellationToken cancellationToken = default)
    {
        if (await storage.FindAsync(id, cancellationToken) is not { } entry)
            return false;

        var stored = storage.StoragePath(entry);
        // The previews were kept by the original paths (a previous version's are the live file's: they stay).
        if (entry.Kind != TrashEntryKind.PreviousVersion && paths.TryResolve(entry.Path, out var original))
        {
            previews.DeleteLater(
                entry.IsFolder
                    ? [.. FileTree.Files(stored).Select(file => original + file[stored.Length..])]
                    : [original]
            );
        }

        if (File.Exists(stored) || Directory.Exists(stored))
            FileTree.Delete(stored);
        storage.TryDeleteHolder(entry);
        await storage.DeleteRowAsync(id, cancellationToken);
        changes.TellEntriesChanged();
        if (actor is not null)
            logger.LogInformation("{Account} deleted {Path} from the trash for good", actor.Name, entry.Path);
        return true;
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

    /// <summary>Stops the purge running; false when none runs.</summary>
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

    /// <summary>The purge starts by itself when the trash is used and it hasn't run for a while.</summary>
    internal void PurgeWhenDue()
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

    /// <summary>Stops the purge running, at the server's shutdown.</summary>
    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _current?.Dispose();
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

        var expired = await storage.ExpiredAsync(days, cancellationToken);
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
}
