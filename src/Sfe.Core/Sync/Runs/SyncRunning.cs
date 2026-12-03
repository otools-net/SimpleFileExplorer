using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>A sync run going on (<see cref="SyncRunner"/>).</summary>
internal sealed class SyncRunning(SyncStart start, SyncProgress progress, JobRun job)
{
    public SyncStart Start { get; } = start;
    public SyncProgress Progress { get; } = progress;

    /// <summary>Counts the bytes, carries the person's access and the run's cancellation.</summary>
    public JobRun Job { get; } = job;

    public Task? Completion { get; set; }

    public SyncRunView View()
    {
        var bytes = Job.View();
        return new SyncRunView(
            Progress.Started,
            Progress.Folder,
            bytes.BytesDone,
            bytes.BytesTotal,
            Start.DryRun,
            Job.Cancellation.IsCancellationRequested,
            Progress.Counts()
        );
    }
}
