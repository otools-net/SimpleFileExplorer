using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>A run of <see cref="TaskHistory"/> in progress.</summary>
public sealed partial class TaskHistory
{
    /// <summary>A run in progress.</summary>
    public sealed class Run
    {
        private readonly TaskHistory _history;
        private int _completed;

        /// <param name="history">The history it is written into.</param>
        /// <param name="id">Its row's id; negative when the row could not be written.</param>
        /// <param name="started">The run's row as it started: task, path, trigger, schedule, time.</param>
        internal Run(TaskHistory history, long id, TaskRun started)
        {
            _history = history;
            Id = id;
            Task = started.Task;
            Path = started.Path;
            Trigger = started.Trigger;
            ScheduleId = started.ScheduleId;
            Started = started.Started;
        }

        /// <summary>Row id; negative when the run could not be written (kept in memory while it runs).</summary>
        public long Id { get; }

        /// <summary>The task running.</summary>
        public BackgroundTaskKind Task { get; }

        /// <summary>A scan's folder, or the connection synced; null for the other tasks.</summary>
        public string? Path { get; }

        /// <summary>What started it.</summary>
        public TaskTrigger Trigger { get; }

        /// <summary>The schedule that started it; null otherwise.</summary>
        public int? ScheduleId { get; }

        /// <summary>When it started (UTC).</summary>
        public DateTime Started { get; }

        /// <summary>The account that started it by hand (<see cref="TaskStarter"/>); null otherwise.</summary>
        public int? StartedBy { get; init; }

        /// <summary>What the task logs while it runs.</summary>
        public TaskRunLog Log { get; } = new();

        /// <summary>Ends the run (once) and stops collecting the flow's log entries.</summary>
        public Task CompleteAsync(TaskOutcome outcome, string? summary)
        {
            if (TaskLogProvider.Current == Log)
                TaskLogProvider.Current = null;
            return Interlocked.Exchange(ref _completed, 1) == 0
                ? _history.CompleteAsync(this, outcome, summary)
                : System.Threading.Tasks.Task.CompletedTask;
        }

        internal TaskRunSummary Summary(TaskOutcome outcome, string? summary, DateTime? finished) =>
            new(Id, Task, Path, Trigger, ScheduleId, Utc(Started), Utc(finished), outcome, summary);

        internal TaskRunDetails Details()
        {
            var (lines, omitted) = Log.Snapshot();
            return new TaskRunDetails(
                Id,
                Task,
                Path,
                Trigger,
                ScheduleId,
                Utc(Started),
                null,
                TaskOutcome.Running,
                null,
                lines,
                omitted
            );
        }
    }
}
