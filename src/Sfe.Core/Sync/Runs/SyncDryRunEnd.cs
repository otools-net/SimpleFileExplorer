namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>How a job's last dry run ended (kept next to its list).</summary>
/// <param name="Ended">When it ended.</param>
/// <param name="Summary">In a sentence, as the task history says it.</param>
public sealed record SyncDryRunEnd(DateTimeOffset Ended, string Summary);
