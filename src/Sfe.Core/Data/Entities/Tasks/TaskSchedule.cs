namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// When to start a background task (see <see cref="Tasks.TaskScheduleService"/>). Times are UTC; weekly schedules run
/// at the time of day <see cref="Start"/> has in the server's time zone.
/// </summary>
public sealed class TaskSchedule
{
    /// <summary>The schedule's id.</summary>
    public int Id { get; set; }

    /// <summary>The task it starts.</summary>
    public Tasks.BackgroundTaskKind Task { get; set; }

    /// <summary>Folder to scan, relative to the library root; null for the whole library and for other tasks.</summary>
    public string? Path { get; set; }

    /// <summary>The sync job a schedule of <see cref="Tasks.BackgroundTaskKind.Sync"/> runs; null for others.</summary>
    public int? JobId { get; set; }

    /// <summary>Once, at an interval, or on days of the week.</summary>
    public Tasks.ScheduleKind Kind { get; set; }

    /// <summary>As <see cref="Tasks.TaskScheduleInput.Start"/>.</summary>
    public DateTime Start { get; set; }

    /// <summary>Minutes between runs of a schedule that repeats by interval.</summary>
    public int IntervalMinutes { get; set; }

    /// <summary>Days of a weekly schedule: bit 0 = Sunday … bit 6 = Saturday.</summary>
    public int Days { get; set; }

    /// <summary>It starts its task; off, it is kept but never runs.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Created or last changed: occurrences before it are not due (a new schedule doesn't run for the past).
    /// </summary>
    public DateTime Updated { get; set; }

    /// <summary>Last time it came due (whether its task could start or not).</summary>
    public DateTime? LastRun { get; set; }
}
