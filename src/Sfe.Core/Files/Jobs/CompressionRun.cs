using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// One compression a job may run: the item it is shown as (<paramref name="Label"/>), the items planned, the person's
/// access, the zip's name and level, the target folder (library path and full path), the free space kept
/// (<paramref name="Margin"/>, bytes) and the settings it read.
/// </summary>
internal sealed record CompressionRun(
    JobRun Job,
    string Label,
    ArchivePlan Plan,
    IArchiveAccess Access,
    string Name,
    int Level,
    string TargetPath,
    string TargetFull,
    long Margin,
    SfeOptions Settings
);
