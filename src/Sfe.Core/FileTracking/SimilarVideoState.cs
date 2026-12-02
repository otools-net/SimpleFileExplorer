namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>Where the comparison of videos stands.</summary>
public enum SimilarVideoState
{
    /// <summary>No comparison since the application started.</summary>
    Idle,

    /// <summary>Comparing now.</summary>
    Running,

    /// <summary>The last comparison finished: its groups are listed.</summary>
    Completed,

    /// <summary>Stopped from the "Background tasks" dialog.</summary>
    Cancelled,

    /// <summary>The last comparison stopped on an error (<see cref="SimilarVideoStatus.Message"/>).</summary>
    Failed,
}
