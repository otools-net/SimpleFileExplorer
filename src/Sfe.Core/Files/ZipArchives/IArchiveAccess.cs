namespace Otools.Net.Sfe.Core.Files.ZipArchives;

/// <summary>The access of the person downloading, asked at each item and each folder of the zip.</summary>
public interface IArchiveAccess
{
    /// <summary>
    /// Whether the root-relative <paramref name="path"/> may go in the zip (rights <c>files.view</c> and
    /// <c>files.download</c>).
    /// </summary>
    ArchiveVerdict Check(string path);

    /// <summary>
    /// The full path really is (through links) among the server's own files or a work folder: never served.
    /// </summary>
    bool IsProtected(string fullPath);

    /// <summary>
    /// As <see cref="IsProtected"/>, for a path with no link on the way (already resolved): no disk access.
    /// </summary>
    bool IsProtectedReal(string realPath);

    /// <summary>
    /// How the zip's note of what was left out names the root-relative <paramref name="path"/>: as it is, unless the
    /// downloader sees only part of the library (a public share names it from what it gives).
    /// </summary>
    string Shown(string path) => path;
}
