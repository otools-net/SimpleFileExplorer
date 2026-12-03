namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>The trash's purge as the task list shows it.</summary>
/// <param name="State">Whether it runs.</param>
/// <param name="Purged">The entries the last or current run deleted.</param>
/// <param name="Started">When the last or current run started; null before the first.</param>
public sealed record TrashPurgeStatus(TrashPurgeState State, int Purged, DateTimeOffset? Started);
