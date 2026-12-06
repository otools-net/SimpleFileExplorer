namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>The jobs that run in the background, shown together in the client's "Background tasks" dialog.</summary>
public enum BackgroundTaskKind
{
    /// <summary>Index scan of a folder (<see cref="Indexing.ScanCoordinator"/>).</summary>
    Scan,

    /// <summary>Pass over the trickplay folders (<see cref="Trickplay.TrickplayService"/>).</summary>
    Trickplay,

    /// <summary>Comparison of the indexed videos (<see cref="FileTracking.SimilarVideoFinder"/>).</summary>
    SimilarVideos,

    /// <summary>Thumbnails requested by the listings: shown and cancelled, but neither started nor scheduled.</summary>
    Thumbnails,

    /// <summary>Deletes for good what has been in the trash too long (<see cref="Files.TrashBin.Trash"/>).</summary>
    TrashPurge,

    /// <summary>
    /// A move or copy between the library and a connection (<see cref="Transfers.Jobs.TransferJobs"/>): one run of the
    /// history per job; not in the task list, neither started, cancelled nor scheduled here (the file jobs' routes).
    /// </summary>
    Transfer,

    /// <summary>
    /// Syncs of the index of connections' files (<see cref="Connections.Indexing.ConnectionIndexes"/>): one run of
    /// the history per connection synced; started from the list or a schedule, it syncs every connection the
    /// library indexes.
    /// </summary>
    ConnectionIndex,

    /// <summary>
    /// A run of a saved sync job (<see cref="Sync.Runs.SyncRunner"/>): one run of the history per run; not in the task
    /// list, started and cancelled through the sync jobs' routes, or by a schedule of the job
    /// (<see cref="TaskScheduleInput.JobId"/>).
    /// </summary>
    Sync,

    /// <summary>
    /// Reads the photo details of the pictures and videos indexed before SFE read them
    /// (<see cref="Indexing.PhotoMetadata.PhotoDetailsTask"/>); runs by itself once after an update when some are due.
    /// </summary>
    PhotoDetails,

    /// <summary>
    /// Hashes the pictures not hashed yet from their thumbnails (<see cref="Indexing.PictureHashes.PictureHashTask"/>);
    /// runs by itself when a library starts and after scans when some are due.
    /// </summary>
    PictureHashes,

    /// <summary>Comparison of the indexed pictures (<see cref="FileTracking.SimilarPictureFinder"/>).</summary>
    SimilarPictures,

    /// <summary>
    /// Reads the music tags of the audio files indexed before SFE read them
    /// (<see cref="Indexing.Music.MusicTagsTask"/>); runs by itself once after an update when some are due.
    /// </summary>
    MusicTags,
}

/// <summary>Where a task of the list stands.</summary>
public enum TaskState
{
    /// <summary>Not running: it can be started.</summary>
    Idle,

    /// <summary>Running now.</summary>
    Running,

    /// <summary>Turned off in the settings.</summary>
    Disabled,

    /// <summary>Turned on, but ffmpeg can't be found.</summary>
    Unavailable,
}

/// <summary>How a run of a task ended.</summary>
public enum TaskOutcome
{
    /// <summary>Still running.</summary>
    Running,

    /// <summary>Ended normally.</summary>
    Completed,

    /// <summary>Stopped by someone.</summary>
    Cancelled,

    /// <summary>Stopped on an error (the summary says which).</summary>
    Failed,

    /// <summary>The server stopped while it ran.</summary>
    Interrupted,

    /// <summary>A schedule came due while the task was already running, or could not run (e.g. turned off).</summary>
    Skipped,
}

/// <summary>What started a run.</summary>
public enum TaskTrigger
{
    /// <summary>Someone, from the web client or the API.</summary>
    Manual,

    /// <summary>A schedule of the "Background tasks" dialog.</summary>
    Schedule,

    /// <summary>The task itself: trickplay at start-up, after a settings change, every <c>RecheckHours</c>.</summary>
    Automatic,
}

/// <summary>When a schedule runs its task.</summary>
public enum ScheduleKind
{
    /// <summary>Once, at its start.</summary>
    Once,

    /// <summary>At its start, then every <c>IntervalMinutes</c>.</summary>
    Interval,

    /// <summary>
    /// On the days of <c>Days</c>, at the time of day of its start (server time); every day = all days.
    /// </summary>
    Weekly,
}

/// <summary>A task as the "Background tasks" dialog shows it.</summary>
/// <param name="Task">The task.</param>
/// <param name="State">Where it stands.</param>
/// <param name="Path">Folder of the scan running (or last run), relative to the library root.</param>
/// <param name="StartedAt">When the run in progress started; null when none runs.</param>
/// <param name="Progress">Share done, from 0 to 1, when the total is known.</param>
/// <param name="Detail">What it is doing, or how it last ended.</param>
/// <param name="CanStart">It can be started now (from the dialog, or by a schedule).</param>
/// <param name="CanCancel">The run in progress can be stopped.</param>
/// <param name="CanSchedule">Schedules can start it.</param>
/// <param name="AutomaticNextRun">When the task will run by itself next (trickplay's periodic check), whatever the
/// schedules.</param>
/// <param name="AutomaticEvery">Hours between those runs; null when it doesn't run by itself.</param>
/// <param name="LastRun">Its last recorded run, running or finished.</param>
public sealed record TaskInfo(
    BackgroundTaskKind Task,
    TaskState State,
    string? Path,
    DateTimeOffset? StartedAt,
    double? Progress,
    string Detail,
    bool CanStart,
    bool CanCancel,
    bool CanSchedule,
    DateTimeOffset? AutomaticNextRun,
    int? AutomaticEvery,
    TaskRunSummary? LastRun
);

/// <summary>Result of starting a task.</summary>
public enum TaskStartResult
{
    /// <summary>Started.</summary>
    Started,

    /// <summary>Already running. Trickplay takes the request anyway: a new pass follows the current one.</summary>
    AlreadyRunning,

    /// <summary>Turned off, ffmpeg missing, or a task that can't be started.</summary>
    Unavailable,
}

/// <param name="Id">The run's id.</param>
/// <param name="Task">The task run.</param>
/// <param name="Path">Folder a scan covers, relative to the library root; the connection synced (its name, null for an
/// account's own) for the connection index; null for the other tasks.</param>
/// <param name="Trigger">What started it.</param>
/// <param name="ScheduleId">Schedule that started the run.</param>
/// <param name="Started">When it started.</param>
/// <param name="Finished">When it ended; null while it runs.</param>
/// <param name="Outcome">How it ended, or that it still runs.</param>
/// <param name="Summary">What it did or why it failed, in a sentence; null when it said nothing.</param>
public record TaskRunSummary(
    long Id,
    BackgroundTaskKind Task,
    string? Path,
    TaskTrigger Trigger,
    int? ScheduleId,
    DateTimeOffset Started,
    DateTimeOffset? Finished,
    TaskOutcome Outcome,
    string? Summary
);

/// <summary>A line of a run's log: what the task logged (from Debug up) while it ran.</summary>
public sealed record TaskLogLine(DateTimeOffset Time, string Level, string Message);

/// <param name="Id">The run's id.</param>
/// <param name="Task">The task run.</param>
/// <param name="Path">As <see cref="TaskRunSummary.Path"/>.</param>
/// <param name="Trigger">What started it.</param>
/// <param name="ScheduleId">Schedule that started the run.</param>
/// <param name="Started">When it started.</param>
/// <param name="Finished">When it ended; null while it runs.</param>
/// <param name="Outcome">How it ended, or that it still runs.</param>
/// <param name="Summary">What it did or why it failed, in a sentence; null when it said nothing.</param>
/// <param name="Log">The lines kept of what it logged.</param>
/// <param name="Omitted">Lines left out in the middle of a long log (the first and the last ones are kept).</param>
public sealed record TaskRunDetails(
    long Id,
    BackgroundTaskKind Task,
    string? Path,
    TaskTrigger Trigger,
    int? ScheduleId,
    DateTimeOffset Started,
    DateTimeOffset? Finished,
    TaskOutcome Outcome,
    string? Summary,
    IReadOnlyList<TaskLogLine> Log,
    int Omitted
) : TaskRunSummary(Id, Task, Path, Trigger, ScheduleId, Started, Finished, Outcome, Summary);

/// <param name="Runs">The page's runs.</param>
/// <param name="Next">Value of <c>before</c> that requests the next (older) page; null on the last one.</param>
public sealed record TaskRunPage(IReadOnlyList<TaskRunSummary> Runs, long? Next);

/// <summary>A schedule as sent and received by the API.</summary>
/// <param name="Task">The task it starts.</param>
/// <param name="Path">Folder to scan, relative to the library root (empty: the whole library); scans only.</param>
/// <param name="Kind">Once, at an interval, or on days of the week.</param>
/// <param name="Start">First run (<see cref="ScheduleKind.Once"/>, <see cref="ScheduleKind.Interval"/>), or the time of
/// day (server time) and the first day it can run (<see cref="ScheduleKind.Weekly"/>).</param>
/// <param name="IntervalMinutes">Time between two runs, for <see cref="ScheduleKind.Interval"/>.</param>
/// <param name="Days">Days of <see cref="ScheduleKind.Weekly"/>: bit 0 = Sunday … bit 6 = Saturday.</param>
/// <param name="Enabled">It starts its task; off, it is kept but never runs.</param>
/// <param name="JobId">The sync job a schedule of <see cref="BackgroundTaskKind.Sync"/> runs (its owner's rights).
/// </param>
public record TaskScheduleInput(
    BackgroundTaskKind Task,
    string? Path,
    ScheduleKind Kind,
    DateTimeOffset Start,
    int IntervalMinutes,
    int Days,
    bool Enabled,
    int? JobId = null
);

/// <param name="Id">The schedule's id.</param>
/// <param name="Task">The task it starts.</param>
/// <param name="Path">A scan's folder; a sync job's name.</param>
/// <param name="Kind">Once, at an interval, or on days of the week.</param>
/// <param name="Start">As <see cref="TaskScheduleInput.Start"/>.</param>
/// <param name="IntervalMinutes">Time between two runs, for <see cref="ScheduleKind.Interval"/>.</param>
/// <param name="Days">Days of <see cref="ScheduleKind.Weekly"/>: bit 0 = Sunday … bit 6 = Saturday.</param>
/// <param name="Enabled">It starts its task; off, it is kept but never runs.</param>
/// <param name="NextRun">When it runs next; null when it is off or a one-off that has run (or was missed).</param>
/// <param name="LastRun">When it last started its task.</param>
/// <param name="JobId">The sync job it runs, for <see cref="BackgroundTaskKind.Sync"/>.</param>
public sealed record TaskScheduleView(
    int Id,
    BackgroundTaskKind Task,
    string? Path,
    ScheduleKind Kind,
    DateTimeOffset Start,
    int IntervalMinutes,
    int Days,
    bool Enabled,
    DateTimeOffset? NextRun,
    DateTimeOffset? LastRun,
    int? JobId
) : TaskScheduleInput(Task, Path, Kind, Start, IntervalMinutes, Days, Enabled, JobId);

/// <summary>Everything the "Background tasks" dialog shows, refreshed while it is open.</summary>
/// <param name="Tasks">The tasks of the list.</param>
/// <param name="Schedules">Every schedule.</param>
/// <param name="ServerTime">The server's clock now, for the times shown.</param>
/// <param name="TimeZone">The server's time zone (IANA id when known): weekly schedules follow its clock.</param>
/// <param name="LogRetentionDays">Days run logs are kept (<c>Tasks:LogRetentionDays</c>).</param>
public sealed record TaskOverview(
    IReadOnlyList<TaskInfo> Tasks,
    IReadOnlyList<TaskScheduleView> Schedules,
    DateTimeOffset ServerTime,
    string TimeZone,
    int LogRetentionDays
);
