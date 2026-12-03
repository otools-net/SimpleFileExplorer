namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A run of a background task, with its log, kept <c>Tasks:LogRetentionDays</c> (see <see cref="Tasks.TaskHistory"/>).
/// </summary>
public sealed class TaskRun
{
    /// <summary>The run's id.</summary>
    public long Id { get; set; }

    /// <summary>The task run.</summary>
    public Tasks.BackgroundTaskKind Task { get; set; }

    /// <summary>Folder a scan covered, relative to the library root.</summary>
    public string? Path { get; set; }

    /// <summary>What started it.</summary>
    public Tasks.TaskTrigger Trigger { get; set; }

    /// <summary>Schedule that started it; not a foreign key, the run outlives its schedule.</summary>
    public int? ScheduleId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Started { get; set; }

    /// <summary>UTC; null while it runs.</summary>
    public DateTime? Finished { get; set; }

    /// <summary>How it ended; running while it runs.</summary>
    public Tasks.TaskOutcome Outcome { get; set; }

    /// <summary>What it did, in a sentence; null while it runs.</summary>
    public string? Summary { get; set; }

    /// <summary>The log lines as JSON (<see cref="Tasks.TaskRunLog"/>).</summary>
    public string? Log { get; set; }
}
