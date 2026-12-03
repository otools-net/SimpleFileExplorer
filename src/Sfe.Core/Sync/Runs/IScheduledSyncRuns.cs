using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>
/// Starts a sync job's run for a schedule that came due (<see cref="TaskScheduleService"/>), as the job's owner: the
/// web host's, which opens the places as the run route does. Absent in the Core's own tests: such schedules are then
/// skipped.
/// </summary>
public interface IScheduledSyncRuns
{
    /// <returns><see cref="TaskStartResult.Started"/>; <see cref="TaskStartResult.AlreadyRunning"/> (the caller records
    /// the schedule skipped); <see cref="TaskStartResult.Unavailable"/> when the run was refused, already recorded as
    /// a failed run saying why (its owner may no longer, a connection to sign in to again...).</returns>
    Task<TaskStartResult> StartAsync(int jobId, int scheduleId, CancellationToken cancellationToken);
}
