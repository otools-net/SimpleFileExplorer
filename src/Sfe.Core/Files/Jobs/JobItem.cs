using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <summary>One item a move or copy works on (<see cref="FileTransfers"/>).</summary>
/// <param name="Path">The item as the request names it.</param>
/// <param name="Source">The item, full path.</param>
/// <param name="SourcePath">The item, in the library.</param>
/// <param name="Destination">Where it goes, full path: under its own name (or the request's new one) until a clash
/// gives it another.</param>
/// <param name="DestinationPath">Where it goes, in the library.</param>
/// <param name="IsFolder">Whether the item is a folder.</param>
internal sealed record JobItem(
    string Path,
    string Source,
    string SourcePath,
    string Destination,
    string DestinationPath,
    bool IsFolder
)
{
    /// <summary>It would stay where it is: <paramref name="target"/> is its folder, and its name is kept.</summary>
    public bool KeepsItsPlace(JobTarget target) =>
        LibraryPaths.PathComparer.Equals(JobPaths.Parent(SourcePath), target.Path)
        && string.Equals(
            System.IO.Path.GetFileName(Source),
            System.IO.Path.GetFileName(Destination),
            StringComparison.Ordinal
        );
}
