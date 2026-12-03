using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// What the end of a library file job (<see cref="FileJobs"/>) refreshes, however it ended: the target's listing, the
/// tags' file counts, and a scan of each folder it copied or extracted.
/// </summary>
public sealed class JobEndings(LibraryPaths paths, LibraryBrowser browser, TagService tags, ScanCoordinator scans)
{
    internal void After(JobRun job)
    {
        browser.Invalidate(paths.TryResolve(job.Request.Target, out var target) ? target : paths.Root);
        tags.InvalidateFileCounts();
        // Copied folders are indexed by a scan of each (none starts while another runs: the next scan does it).
        foreach (var folder in job.CopiedFolders)
            scans.TryStart(folder, TaskTrigger.Automatic);
    }
}
