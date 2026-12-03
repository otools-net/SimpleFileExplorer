namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>Where an archive's catalog stands when asked for: ready, being built, failed or not started.</summary>
/// <param name="Status">Ready, building, failed or limited.</param>
/// <param name="Catalog">The catalog, when ready.</param>
/// <param name="Read">Entries read so far, while it is being built.</param>
/// <param name="Error">Why the build failed, for the person.</param>
public sealed record ArchiveCatalogState(
    ArchiveCatalogStatus Status,
    ArchiveCatalog? Catalog = null,
    long Read = 0,
    string? Error = null
);
