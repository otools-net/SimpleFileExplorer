using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>One item of a move, copy or extraction, and what became of it.</summary>
/// <param name="Path">Where it was (root-relative).</param>
/// <param name="NewPath">Where it is now (moved, or the copy); null when not done.</param>
/// <param name="Status">Done, or why not.</param>
/// <param name="Message">Why it was not done, for the person (never a server path).</param>
/// <param name="Merged">A folder merged into the folder of its name there (<paramref name="NewPath"/>, which held
/// other items before): moving it back would take them too.</param>
public sealed record FileJobItem(
    string Path,
    string? NewPath,
    FileOperationStatus Status,
    string? Message = null,
    bool Merged = false
);
