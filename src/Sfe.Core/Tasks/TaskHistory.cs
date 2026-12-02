using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>
/// Records the runs of the background tasks in <c>TaskRuns</c>, with their logs, for the "Background tasks" dialog's
/// history, and forgets them after <see cref="TaskOptions.LogRetentionDays"/>. A run is written when it starts (so a
/// server stopping in the middle leaves it to <see cref="RecoverAsync"/>), and its log when it ends; until then the
/// log lives in memory. The tasks work without the index: when the database can't be written, runs are only kept in
/// memory while they run.
/// </summary>
public sealed partial class TaskHistory(
    IDbContextFactory<SfeDbContext> dbFactory,
    IOptionsMonitor<SfeOptions> options,
    TaskEndings endings,
    ILogger<TaskHistory> logger
)
{
    /// <summary>Runs in a page of the history when no limit is asked for.</summary>
    public const int DefaultPageSize = 50;

    /// <summary>Most runs in a page of the history.</summary>
    public const int MaxPageSize = 500;

    private const int MaxSummaryLength = 1000;

    private readonly ConcurrentDictionary<long, Run> _active = new();
    private readonly ConcurrentDictionary<BackgroundTaskKind, TaskRunSummary> _last = new();
    private volatile bool _lastLoaded;
    private long _memoryIds;

    /// <summary>
    /// Starts recording a run: from now on, what the calling async flow logs goes into its log. Call it from the run's
    /// own method (see <see cref="TaskLogProvider.Current"/>), and end the run with <see cref="Run.CompleteAsync"/>.
    /// </summary>
    public Run Begin(BackgroundTaskKind task, string? path, TaskTrigger trigger, int? scheduleId = null)
    {
        var row = new TaskRun
        {
            Task = task,
            Path = path,
            Trigger = trigger,
            ScheduleId = scheduleId,
            Started = DateTime.UtcNow,
            Outcome = TaskOutcome.Running,
        };
        var id = TryInsert(row);
        var startedBy = trigger == TaskTrigger.Manual ? TaskStarter.Current : null;
        var run = new Run(this, id, row) { StartedBy = startedBy };
        _active[id] = run;
        _last[task] = run.Summary(TaskOutcome.Running, null, null);
        TaskLogProvider.Current = run.Log;
        return run;
    }

    /// <summary>Records a schedule that came due while its task could not start.</summary>
    public async Task RecordSkippedAsync(
        BackgroundTaskKind task,
        string? path,
        int scheduleId,
        string reason,
        CancellationToken cancellationToken = default
    )
    {
        var now = DateTime.UtcNow;
        var row = new TaskRun
        {
            Task = task,
            Path = path,
            Trigger = TaskTrigger.Schedule,
            ScheduleId = scheduleId,
            Started = now,
            Finished = now,
            Outcome = TaskOutcome.Skipped,
            Summary = Truncate(reason),
        };
        await TryAddSkippedAsync(row, cancellationToken);
    }

    /// <summary>The skipped run written; best effort (a failure is only logged).</summary>
    private async Task TryAddSkippedAsync(TaskRun row, CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            db.TaskRuns.Add(row);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot record the skipped run of {Task}", row.Task);
        }
    }

    /// <summary>
    /// Runs newest first, of one task or all; <paramref name="before"/>: <see cref="TaskRunPage.Next"/> of the previous
    /// page.
    /// </summary>
    public async Task<TaskRunPage> ListAsync(
        BackgroundTaskKind? task,
        long? before,
        int? limit,
        CancellationToken cancellationToken = default
    )
    {
        var size = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.TaskRuns.AsNoTracking();
        if (task is { } kind)
            query = query.Where(r => r.Task == kind);
        if (before is { } id)
            query = query.Where(r => r.Id < id);
        var rows = await query
            .OrderByDescending(r => r.Id)
            .Take(size + 1)
            .Select(r => new
            {
                r.Id,
                r.Task,
                r.Path,
                r.Trigger,
                r.ScheduleId,
                r.Started,
                r.Finished,
                r.Outcome,
                r.Summary,
            })
            .ToListAsync(cancellationToken);
        var runs = rows.Take(size)
            .Select(r => new TaskRunSummary(
                r.Id,
                r.Task,
                r.Path,
                r.Trigger,
                r.ScheduleId,
                Utc(r.Started),
                Utc(r.Finished),
                r.Outcome,
                r.Summary
            ))
            .ToList();
        return new TaskRunPage(runs, rows.Count > size ? runs[^1].Id : null);
    }

    /// <summary>A run with its log: live while it runs.</summary>
    public async Task<TaskRunDetails?> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        if (_active.TryGetValue(id, out var active))
            return active.Details();
        if (id <= 0)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.TaskRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (row is null)
            return null;
        var (lines, omitted) = TaskRunLog.Deserialize(row.Log);
        return new TaskRunDetails(
            row.Id,
            row.Task,
            row.Path,
            row.Trigger,
            row.ScheduleId,
            Utc(row.Started),
            Utc(row.Finished),
            row.Outcome,
            row.Summary,
            lines,
            omitted
        );
    }

    /// <summary>The last run of each task that ran (or runs), for the task list.</summary>
    public async Task<IReadOnlyDictionary<BackgroundTaskKind, TaskRunSummary>> LastRunsAsync(
        CancellationToken cancellationToken = default
    )
    {
        if (!_lastLoaded)
            _lastLoaded = await TryLoadLastRunsAsync(cancellationToken);

        return new Dictionary<BackgroundTaskKind, TaskRunSummary>(_last);
    }

    /// <summary>
    /// <see cref="LoadLastRunsAsync"/>; false when the database could not be read (logged, tried again next time).
    /// </summary>
    private async Task<bool> TryLoadLastRunsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await LoadLastRunsAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Cannot read the last task runs");
            return false;
        }
    }

    /// <summary>
    /// Reads the last run of each task from the database, once: runs recorded since are added as they end.
    /// </summary>
    private async Task LoadLastRunsAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var kind in Enum.GetValues<BackgroundTaskKind>())
        {
            var row = await db
                .TaskRuns.AsNoTracking()
                .Where(r => r.Task == kind && r.Outcome != TaskOutcome.Skipped)
                .OrderByDescending(r => r.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (row is null)
                continue;
            _last.TryAdd(
                kind,
                new TaskRunSummary(
                    row.Id,
                    row.Task,
                    row.Path,
                    row.Trigger,
                    row.ScheduleId,
                    Utc(row.Started),
                    Utc(row.Finished),
                    row.Outcome,
                    row.Summary
                )
            );
        }
    }

    /// <summary>Deletes the finished runs; returns how many.</summary>
    public async Task<int> ClearAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var deleted = await db
            .TaskRuns.Where(r => r.Outcome != TaskOutcome.Running)
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var (kind, last) in _last)
        {
            if (last.Outcome != TaskOutcome.Running)
                _last.TryRemove(kind, out _);
        }

        return deleted;
    }

    /// <summary>Forgets the runs that finished more than <see cref="TaskOptions.LogRetentionDays"/> ago.</summary>
    public async Task PurgeAsync(CancellationToken cancellationToken = default)
    {
        var days = options.CurrentValue.Tasks.LogRetentionDays;
        if (days <= 0)
            return;
        await TryPurgeAsync(days, cancellationToken);
    }

    /// <summary>The runs finished more than <paramref name="days"/> ago deleted; best effort (logged).</summary>
    private async Task TryPurgeAsync(int days, CancellationToken cancellationToken)
    {
        try
        {
            var limit = DateTime.UtcNow.AddDays(-days);
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var deleted = await db
                .TaskRuns.Where(r => r.Finished != null && r.Finished < limit)
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted > 0)
                logger.LogInformation("Forgot {Count} task runs older than {Days} days", deleted, days);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot purge the task history");
        }
    }

    /// <summary>At start-up: runs still marked running were cut short by the server stopping.</summary>
    public async Task RecoverAsync(CancellationToken cancellationToken = default)
    {
        await TryMarkInterruptedAsync(cancellationToken);
    }

    /// <summary>The runs marked running, and not running here, marked interrupted; best effort (logged).</summary>
    private async Task TryMarkInterruptedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var active = _active.Keys.ToList();
            await db
                .TaskRuns.Where(r => r.Outcome == TaskOutcome.Running && !active.Contains(r.Id))
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(r => r.Outcome, TaskOutcome.Interrupted)
                            .SetProperty(r => r.Finished, r => r.Started)
                            .SetProperty(r => r.Summary, "The server stopped while it ran."),
                    cancellationToken
                );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cannot read the task history: is the database initialized?");
        }
    }

    /// <summary>
    /// The run's row written, its id returned; when it can't be (logged), a negative id kept only in memory.
    /// </summary>
    private long TryInsert(TaskRun row)
    {
        try
        {
            using var db = dbFactory.CreateDbContext();
            db.TaskRuns.Add(row);
            db.SaveChanges();
            return row.Id;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cannot record the run of {Task}: it is only shown while it runs", row.Task);
            return -Interlocked.Increment(ref _memoryIds);
        }
    }

    private async Task CompleteAsync(Run run, TaskOutcome outcome, string? summary)
    {
        var finished = DateTime.UtcNow;
        summary = summary is null ? null : Truncate(summary);
        if (run.Id > 0)
            await TryRecordEndAsync(run, outcome, summary, finished);

        var ended = _last[run.Task] = run.Summary(outcome, summary, finished);
        _active.TryRemove(run.Id, out _);
        endings.Add(new TaskEnding(ended, run.StartedBy));
        await PurgeAsync();
    }

    /// <summary>The run's end and log written into its row; best effort (a failure is only logged).</summary>
    private async Task TryRecordEndAsync(Run run, TaskOutcome outcome, string? summary, DateTime finished)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            await db
                .TaskRuns.Where(r => r.Id == run.Id)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(r => r.Finished, finished)
                        .SetProperty(r => r.Outcome, outcome)
                        .SetProperty(r => r.Summary, summary)
                        .SetProperty(r => r.Log, run.Log.Serialize())
                );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cannot record the end of the run of {Task}", run.Task);
        }
    }

    private static string Truncate(string text) =>
        text.Length > MaxSummaryLength ? text[..MaxSummaryLength] + "…" : text;

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
