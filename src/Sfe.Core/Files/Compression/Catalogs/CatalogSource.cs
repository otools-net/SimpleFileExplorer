using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>The archive an <see cref="ArchiveCatalog"/> is built from, and how its list is read.</summary>
/// <param name="ArchivePath">Full path of the archive.</param>
/// <param name="Format">The archive's format.</param>
/// <param name="Options">Limits of the list: entries, depth, a 7z list's size.</param>
/// <param name="Password">Of an archive whose names are encrypted; null when they are in clear.</param>
public sealed record CatalogSource(
    string ArchivePath,
    ArchiveFormat Format,
    ArchiveOptions Options,
    string? Password = null
);
