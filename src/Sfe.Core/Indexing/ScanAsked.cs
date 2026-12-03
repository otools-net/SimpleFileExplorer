using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>A scan <see cref="ScanCoordinator"/> started: its folder, its progress, who asked.</summary>
/// <param name="FullPath">The folder scanned, full path.</param>
/// <param name="RelativePath">The folder scanned, in the library.</param>
/// <param name="Progress">Its counts, read by the scan's status.</param>
/// <param name="Trigger">How it was started, for the run history.</param>
/// <param name="ScheduleId">The schedule starting it, for the run history.</param>
internal sealed record ScanAsked(
    string FullPath,
    string? RelativePath,
    ScanProgress Progress,
    TaskTrigger Trigger,
    int? ScheduleId
);
