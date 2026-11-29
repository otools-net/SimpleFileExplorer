namespace Otools.Net.Sfe.Core.Sync;

/// <summary>A sync job as saved or changed (<see cref="SyncJobStore"/>).</summary>
/// <param name="Name">Shown in the list and the task history.</param>
/// <param name="Source">The folder copied.</param>
/// <param name="Target">The folder it is copied into.</param>
/// <param name="Mode"><see cref="SyncMode.Copy"/> for now.</param>
/// <param name="ForGoodAllowed">
/// The owner's tick for a target without a trash: what the job replaces there is gone for good.
/// </param>
public sealed record SyncJobInput(
    string? Name,
    SyncPlace? Source,
    SyncPlace? Target,
    SyncMode Mode = SyncMode.Copy,
    bool ForGoodAllowed = false
);
