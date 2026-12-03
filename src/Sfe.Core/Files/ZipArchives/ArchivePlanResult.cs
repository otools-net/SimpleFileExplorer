using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Files.ZipArchives;

/// <summary>What planning a zip of library items answered: the plan, or why there is none.</summary>
/// <param name="Status">Done, or why the zip can't be made.</param>
/// <param name="Plan">The files and folders that go into the zip; null when it can't be made.</param>
/// <param name="Message">Why it can't be made, for the person.</param>
public sealed record ArchivePlanResult(FileOperationStatus Status, ArchivePlan? Plan, string? Message)
{
    /// <summary>No plan, and why.</summary>
    public static ArchivePlanResult Fail(FileOperationStatus status, string message) => new(status, null, message);
}
