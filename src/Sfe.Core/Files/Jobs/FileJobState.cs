namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>Where a file job is.</summary>
public enum FileJobState
{
    /// <summary>Working through its items.</summary>
    Running,

    /// <summary>Waits for the person's answer to a name clash (<see cref="FileJobView.Conflict"/>).</summary>
    Waiting,

    /// <summary>Done: every item was handled (some may have failed or been skipped).</summary>
    Completed,

    /// <summary>Stopped by the person; what was done stays.</summary>
    Cancelled,
}
