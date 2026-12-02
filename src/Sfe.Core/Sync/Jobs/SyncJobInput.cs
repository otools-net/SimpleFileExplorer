using Otools.Net.Sfe.Core.Sync.Deletes;

namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>A sync job as saved or changed (<see cref="SyncJobStore"/>).</summary>
/// <param name="Name">Shown in the list and the task history.</param>
/// <param name="Source">The folder copied.</param>
/// <param name="Target">The folder it is copied into.</param>
/// <param name="Mode">Copy the changes, or mirror the folder (deleting what the source no longer has).</param>
/// <param name="ForGoodAllowed">
/// The owner's tick for a target without a trash: what the job replaces or deletes there is gone for good.
/// </param>
/// <param name="Exclusions">Name patterns left out at both sides (<see cref="SyncExclusions"/>).</param>
/// <param name="DeleteLimitPercent">
/// A mirror deletes nothing past this share of the target's files (1–100; null:
/// <see cref="SyncGuards.DefaultPercent"/>).
/// </param>
/// <param name="DeleteLimitCount">A mirror deletes nothing past this many files; null: no such limit.</param>
public sealed record SyncJobInput(
    string? Name,
    SyncPlace? Source,
    SyncPlace? Target,
    SyncMode Mode = SyncMode.Copy,
    bool ForGoodAllowed = false,
    IReadOnlyList<string>? Exclusions = null,
    int? DeleteLimitPercent = null,
    int? DeleteLimitCount = null
);
