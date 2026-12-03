namespace Otools.Net.Sfe.Core.Files.PropertyReads;

/// <summary>What the disk says of a file or folder, beyond what a listing shows.</summary>
/// <param name="Path">Root-relative path.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsFolder">A folder, not a file.</param>
/// <param name="Size">Bytes of a file; null for a folder.</param>
/// <param name="Created">When it was created; null when the file system doesn't keep it.</param>
/// <param name="Modified">When it was last changed.</param>
/// <param name="Accessed">When it was last read; null when the file system doesn't keep it.</param>
/// <param name="Hidden">Hidden by the system: a name starting with a dot, or the hidden attribute (Windows).</param>
/// <param name="ReadOnly">The disk marks it read-only.</param>
/// <param name="IsLink">A symbolic link or junction (its target is not told: it may be outside the library).</param>
public sealed record ItemDetails(
    string Path,
    string Name,
    bool IsFolder,
    long? Size,
    DateTimeOffset? Created,
    DateTimeOffset Modified,
    DateTimeOffset? Accessed,
    bool Hidden,
    bool ReadOnly,
    bool IsLink
);
