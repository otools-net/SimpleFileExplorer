namespace Otools.Net.Sfe.Core.Sync;

/// <summary>A file or folder a sync run left alone or could not handle.</summary>
/// <param name="Path">Relative to the job's folders.</param>
public sealed record SyncProblem(string Path, SyncProblemKind Kind, string Message);
