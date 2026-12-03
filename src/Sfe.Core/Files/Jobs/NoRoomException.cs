namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>The drive would keep less free space than the server's margin (a job's copy, zip or extraction).</summary>
internal sealed class NoRoomException(string message) : IOException(message);
