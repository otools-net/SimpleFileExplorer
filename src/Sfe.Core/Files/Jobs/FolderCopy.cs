namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>A folder being copied by a job (<see cref="LibraryCopies.FolderAsync"/>), or a folder below it.</summary>
/// <param name="Source">The folder copied, full path.</param>
/// <param name="SourcePath">The folder copied, in the library.</param>
/// <param name="Destination">Where its copy is written, full path (inside the partial folder).</param>
/// <param name="Skipped">What was left out, in the library: links, work folders, unseen folders.</param>
internal sealed record FolderCopy(string Source, string SourcePath, string Destination, List<string> Skipped);
