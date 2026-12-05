namespace Otools.Net.Sfe.Core.Search;

/// <summary>What a <c>health:</c> term looks for (<see cref="HealthFilter"/>).</summary>
public enum HealthCheck
{
    /// <summary><c>health:temp</c>: temporary and junk files, by their names (<see cref="JunkNames"/>).</summary>
    Temporary,

    /// <summary>
    /// <c>health:badext</c>: files whose first bytes are not what their extension says (a scan's
    /// <see cref="Indexing.FileHealthFlags.ExtensionMismatch"/>).
    /// </summary>
    BadExtension,

    /// <summary>
    /// <c>health:broken</c>: pictures whose size, and videos and audio files whose length, the scan tried and failed to
    /// read (stored as 0).
    /// </summary>
    Broken,

    /// <summary>
    /// <c>health:name</c>: names Windows or other systems refuse (a scan's
    /// <see cref="Indexing.FileHealthFlags.RefusedName"/>).
    /// </summary>
    RefusedName,
}
