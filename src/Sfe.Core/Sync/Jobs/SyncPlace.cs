namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>One side of a sync job: the library (no connection) or a connection, and a folder there.</summary>
/// <param name="Connection">The connection's id; null for the library.</param>
/// <param name="Path">The folder, relative to the place's root ("" or null for the root).</param>
public sealed record SyncPlace(int? Connection, string? Path);
