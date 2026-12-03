namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>A sync run going on, as its job's routes show it.</summary>
/// <param name="Started">When the run started.</param>
/// <param name="Folder">The folder compared now, relative to the job's folders.</param>
/// <param name="BytesDone">Bytes copied so far.</param>
/// <param name="BytesTotal">Bytes of the files copied or being copied so far (it grows as the run finds them).</param>
/// <param name="DryRun">A dry run: nothing is written, its list grows as it goes.</param>
/// <param name="Cancelling">Asked to stop: it ends after the file it writes.</param>
/// <param name="Counts">What it did so far.</param>
public sealed record SyncRunView(
    DateTimeOffset Started,
    string? Folder,
    long BytesDone,
    long BytesTotal,
    bool DryRun,
    bool Cancelling,
    SyncCounts Counts
);
