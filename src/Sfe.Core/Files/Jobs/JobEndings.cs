using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// What the end of a library file job (<see cref="FileJobs"/>) refreshes, however it ended: the target's listing, the
/// tags' file counts, and a scan of each folder it copied or extracted; and what it did, kept in the activity.
/// </summary>
public sealed class JobEndings(
    LibraryPaths paths,
    LibraryBrowser browser,
    TagService tags,
    ScanCoordinator scans,
    ActivityRecorder activity
)
{
    internal void After(JobRun job)
    {
        browser.Invalidate(paths.TryResolve(job.Request.Target, out var target) ? target : paths.Root);
        tags.InvalidateFileCounts();
        // Copied folders are indexed by a scan of each (none starts while another runs: the next scan does it).
        foreach (var folder in job.CopiedFolders)
            scans.TryStart(folder, TaskTrigger.Automatic);
        Record(job);
    }

    /// <summary>
    /// The items the job moved, copied or wrote (an extraction's, a zip), grouped by folder: one call, never one per
    /// item, so a job of thousands queues a few lines.
    /// </summary>
    private void Record(JobRun job)
    {
        if (!activity.IsOn)
            return;
        var kind = job.Request.Kind switch
        {
            FileJobKind.Move => ActivityKind.Moved,
            FileJobKind.Copy => ActivityKind.Copied,
            _ => ActivityKind.Added,
        };
        var items = job.View()
            .Results.Where(i => i.Status == FileOperationStatus.Done && i.NewPath is not null)
            .Select(i => ItemOf(i, kind))
            .OfType<ActivityItem>()
            .ToList();
        activity.Items(kind, job.Actor, items);
    }

    private ActivityItem? ItemOf(FileJobItem item, ActivityKind kind)
    {
        if (!paths.TryResolve(item.NewPath, out var to))
            return null;
        string? from = null;
        if (kind != ActivityKind.Added && !paths.TryResolve(item.Path, out from))
            return null;
        return new ActivityItem(to, Directory.Exists(to), from);
    }
}
