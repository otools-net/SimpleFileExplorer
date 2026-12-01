namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>A run of <see cref="TaskHistory"/> in progress.</summary>
public sealed partial class TaskHistory
{
    /// <summary>A run in progress.</summary>
    public sealed class Run
    {
        private readonly TaskHistory _history;
        private int _completed;

        internal Run(
            TaskHistory history,
            long id,
            BackgroundTaskKind task,
            string? path,
            TaskTrigger trigger,
            int? scheduleId,
            DateTime started
        )
        {
            _history = history;
            Id = id;
            Task = task;
            Path = path;
            Trigger = trigger;
            ScheduleId = scheduleId;
            Started = started;
        }

        /// <summary>Row id; negative when the run could not be written (kept in memory while it runs).</summary>
        public long Id { get; }

        public BackgroundTaskKind Task { get; }
        public string? Path { get; }
        public TaskTrigger Trigger { get; }
        public int? ScheduleId { get; }
        public DateTime Started { get; }

        /// <summary>The account that started it by hand (<see cref="TaskStarter"/>); null otherwise.</summary>
        public int? StartedBy { get; init; }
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
