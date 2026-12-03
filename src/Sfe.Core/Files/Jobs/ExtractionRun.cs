namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>
/// One archive being extracted by a job: the item's path as asked, the archive, the partial folder it goes into
/// (named after <paramref name="Stem"/>) and the target folder (library path and full path).
/// </summary>
internal sealed record ExtractionRun(
    JobRun Job,
    string Path,
    ArchiveToExtract Archive,
    string Partial,
    string Stem,
    string TargetPath,
    string TargetFull
);
