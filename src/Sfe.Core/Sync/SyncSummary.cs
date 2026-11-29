using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Sync;

/// <summary>A sync run in a sentence, for the task history and the job's last result.</summary>
internal static class SyncSummary
{
    public static string Of(SyncStart start, SyncCounts counts, TaskOutcome outcome, string? stopped)
    {
        var job = start.Job;
        var parts = new List<string>
        {
            $"{counts.Copied:N0} copied",
            $"{counts.Replaced:N0} replaced",
            $"{counts.Unchanged + counts.Adopted:N0} already there",
        };
        if (counts.Conflicts > 0)
            parts.Add($"{counts.Conflicts:N0} changed at the target, left alone");
        if (counts.Failed > 0)
            parts.Add($"{counts.Failed:N0} failed");
        if (counts.LeftOut > 0)
            parts.Add($"{counts.LeftOut:N0} left out");
        var ended = outcome switch
        {
            TaskOutcome.Cancelled => " Cancelled.",
            TaskOutcome.Failed => $" Stopped: {stopped}",
            _ => "",
        };
        var text =
            $"{start.Actor.Name} synced “{job.Name}” from {Place(job.SourcePath, start.SourceText)} to "
            + $"{Place(job.TargetPath, start.TargetText)}: {string.Join(", ", parts)}.{ended}";
        return text.Length <= MaxLength ? text : text[..(MaxLength - 1)] + "…";
    }

    /// <summary>The longest summary kept (the column's length).</summary>
    private const int MaxLength = 1000;

    private static string Place(string folder, string place) => folder.Length > 0 ? $"“{folder}” in {place}" : place;
}
