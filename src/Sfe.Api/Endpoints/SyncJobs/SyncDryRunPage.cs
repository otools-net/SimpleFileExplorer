using Otools.Net.Sfe.Core.Sync.RunFiles;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>A page of a sync job's last dry run: what it would copy, replace, delete or leave alone.</summary>
/// <param name="Ended">When it ended; null while it runs (the list grows).</param>
/// <param name="Summary">How it went, in a sentence; null while it runs.</param>
/// <param name="Items">What the run would do, file by file.</param>
/// <param name="Next">Where the next page starts (<c>after</c>); null at the end.</param>
public sealed record SyncDryRunPage(
    DateTimeOffset? Ended,
    string? Summary,
    IReadOnlyList<SyncListItem> Items,
    long? Next
);
