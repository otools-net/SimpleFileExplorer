namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The scan of a library, as the scan page shows it.</summary>
/// <param name="State">Running, or how the last scan ended.</param>
/// <param name="Path">The folder scanned, relative to the library root; null before the first scan.</param>
/// <param name="StartedAt">When the scan started.</param>
/// <param name="FinishedAt">When it ended; null while it runs.</param>
/// <param name="DirectoriesScanned">Folders scanned.</param>
/// <param name="FilesIndexed">New or changed files written to the index.</param>
/// <param name="Removed">Files and folders removed from the index because they no longer exist.</param>
/// <param name="DirectoriesQueued">Folders found and still waiting to be scanned.</param>
/// <param name="Errors">Folders that couldn't be indexed (logged).</param>
/// <param name="CurrentDirectory">A folder being scanned now (relative when inside the library).</param>
/// <param name="Message">Why the scan failed; null otherwise.</param>
/// <param name="Relinked">Missing (tagged) files found again after the scan, moved or renamed, and given back their
/// tags.</param>
/// <param name="Missing">Tagged files no longer found, waiting to be relinked (after the scan; null before).</param>
public sealed record ScanStatus(
    ScanState State,
    string? Path,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int DirectoriesScanned,
    int DirectoriesQueued,
    int FilesIndexed,
    int Removed,
    int Errors,
    string? CurrentDirectory,
    string? Message,
    int Relinked = 0,
    int? Missing = null
);
