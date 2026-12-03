namespace Otools.Net.Sfe.Core.Files.Compression.Catalogs;

/// <summary>What a catalog holds, and whether its list is whole.</summary>
/// <param name="Format">The archive's format.</param>
/// <param name="Entries">Entries listed (files, links…).</param>
/// <param name="Folders">Folders listed, written in the archive or implied by the entries' paths.</param>
/// <param name="LeftOut">Entries left out of the list, each with its reason.</param>
/// <param name="Complete">False when the read stopped (a limit, a broken archive): the view says why, from
/// <paramref name="Stopped"/>, and never shows the part read as the whole archive.</param>
/// <param name="Stopped">Why the read stopped, for the person; null when the list is whole.</param>
/// <param name="NeedsPassword">The read stopped at a password (the archive's list is encrypted).</param>
public sealed record ArchiveCatalogSummary(
    ArchiveFormat Format,
    long Entries,
    long Folders,
    long LeftOut,
    bool Complete,
    string? Stopped,
    bool NeedsPassword = false
);
