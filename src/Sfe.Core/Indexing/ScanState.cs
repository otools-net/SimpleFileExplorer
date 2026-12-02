namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>Where the scan of a library is.</summary>
public enum ScanState
{
    /// <summary>No scan ran since the server started.</summary>
    Idle,

    /// <summary>A scan is running.</summary>
    Running,

    /// <summary>The last scan went to its end.</summary>
    Completed,

    /// <summary>The last scan was stopped.</summary>
    Cancelled,

    /// <summary>The last scan stopped on an error (<see cref="ScanStatus.Message"/>).</summary>
    Failed,
}
