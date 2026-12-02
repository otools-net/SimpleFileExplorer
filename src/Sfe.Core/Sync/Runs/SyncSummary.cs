using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>A sync run in a sentence, for the task history and the job's last result (or its dry run's).</summary>
internal static class SyncSummary
{
    /// <summary>The longest summary kept (the column's length).</summary>
    private const int MaxLength = 1000;

    public static string Of(SyncStart start, SyncCounts counts, SyncEnd end)
    {
        var job = start.Job;
        var dry = start.DryRun;
        var parts = new List<string>
        {
            dry ? $"{counts.Copied:N0} to copy" : $"{counts.Copied:N0} copied",
            dry ? $"{counts.Replaced:N0} to replace" : $"{counts.Replaced:N0} replaced",
        };
        if (job.Mode == SyncMode.Mirror)
            parts.Add(dry ? $"{counts.Deleted:N0} to delete" : $"{counts.Deleted:N0} deleted");
        parts.Add($"{counts.Unchanged + counts.Adopted:N0} already there");
        if (counts.Conflicts > 0)
            parts.Add($"{counts.Conflicts:N0} changed at the target, left alone");
        if (counts.Failed > 0)
            parts.Add($"{counts.Failed:N0} failed");
        if (counts.LeftOut > 0)
            parts.Add($"{counts.LeftOut:N0} left out");
        if (counts.Excluded > 0)
            parts.Add($"{counts.Excluded:N0} excluded");
        var from = Place(job.SourcePath, start.SourceText);
        var to = Place(job.TargetPath, start.TargetText);
        var text = dry
            ? $"{start.Actor.Name} tried “{job.Name}” (a dry run, nothing written) from {from} to {to}: "
            : $"{start.Actor.Name} synced “{job.Name}” from {from} to {to}: ";
        text += $"{string.Join(", ", parts)}.{Ended(end, dry)}";
        return text.Length <= MaxLength ? text : text[..(MaxLength - 1)] + "…";
    }

    private static string Ended(SyncEnd end, bool dry) =>
        end switch
        {
            { Outcome: TaskOutcome.Cancelled } => " Cancelled.",
            { Stopped: { } stopped } => $" Stopped: {stopped}",
            { Held: { } held } when dry => $" The deletes would be held: {held}",
            { Held: { } held } => $" Nothing was deleted: {held}",
            _ => "",
        };

    private static string Place(string folder, string place) => folder.Length > 0 ? $"“{folder}” in {place}" : place;
}
