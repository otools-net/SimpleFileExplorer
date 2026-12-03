namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>A sync run that can't go on (one of its folders is missing): its message ends the run.</summary>
public sealed class SyncStoppedException(string message) : Exception(message);
