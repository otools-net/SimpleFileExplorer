namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <param name="Id">Its row in the catalog; 1 for the archive's top.</param>
/// <param name="ParentId">The folder it is in; 0 for the top.</param>
/// <param name="Name">Its name; empty for the top.</param>
/// <param name="Depth">Folders above it; 0 for the top.</param>
/// <param name="Time">Its modified time as stored; null when the archive has none for it.</param>
/// <summary>A folder of an archive's catalog.</summary>
/// <param name="Folders">Folders right inside it.</param>
/// <param name="Files">Entries right inside it (files, links…).</param>
/// <param name="AllFiles">Files in its whole tree; <paramref name="Size"/> and <paramref name="Packed"/> are
/// theirs.</param>
/// <param name="Size">Bytes of its files once extracted.</param>
/// <param name="Packed">Bytes of its files in the archive.</param>
public sealed record ArchiveFolder(
    long Id,
    long ParentId,
    string Name,
    int Depth,
    DateTime? Time,
    long Folders,
    long Files,
    long AllFiles,
    long Size,
    long Packed
);
