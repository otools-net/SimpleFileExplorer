using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>How a sync run ended (<see cref="SyncRunner"/>).</summary>
/// <param name="Outcome">Completed, cancelled or failed.</param>
/// <param name="Stopped">Why it stopped before the end, in a sentence.</param>
/// <param name="Held">Why a mirror's deletes were held (or would be, in a dry run).</param>
internal sealed record SyncEnd(TaskOutcome Outcome, string? Stopped = null, string? Held = null)
{
    /// <summary>The walk went to its end: the source's files all counted (unless a folder was unread).</summary>
    public bool Walked { get; init; }
}
