namespace Otools.Net.Sfe.Api.Endpoints.Scanning;

/// <param name="Path">Folder to index, relative to the library root; empty for the whole library.</param>
public sealed record ScanRequest(string? Path);

/// <summary>What the index holds of a folder, before removing it from the index.</summary>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="Indexed">The folder itself is in the index.</param>
/// <param name="Directories">The folder and its sub-folders in the index.</param>
/// <param name="Files">The files in them.</param>
/// <param name="TaggedFiles">Of the files, those with tags.</param>
/// <param name="Excluded">The folder is in the scans' excluded folders (<c>Scan:ExcludedFolders</c>).</param>
/// <param name="KeptFiles">Of the files, those that removing the folder keeps as missing files (when relinking is on):
/// with tags, a rating, favourites, collections or a description.</param>
public sealed record IndexedFolder(
    string Path,
    bool Indexed,
    int Directories,
    int Files,
    int TaggedFiles,
    bool Excluded,
    int KeptFiles
);

/// <summary>What removing a folder from the index did.</summary>
/// <param name="Path">The folder, relative to the library root.</param>
/// <param name="Directories">Folders removed from the index (the folder and its sub-folders).</param>
/// <param name="Files">Files removed from the index.</param>
/// <param name="TaggedFiles">Of the files, those with tags.</param>
/// <param name="Excluded">The folder was added to the excluded folders.</param>
/// <param name="KeptFiles">Of the files, those kept as missing files (when relinking is on): with tags, a rating,
/// favourites, collections or a description.</param>
public sealed record RemovedFromIndex(
    string Path,
    int Directories,
    int Files,
    int TaggedFiles,
    bool Excluded,
    int KeptFiles
);

/// <summary>
/// Puts a folder on the lists that keep it out of scans, trickplay or thumbnails (true), or takes it off (false); null
/// leaves a list alone.
/// </summary>
/// <param name="Path">The folder, relative to the library root (not the root itself).</param>
/// <param name="Scan">Kept out of scans.</param>
/// <param name="Trickplay">Kept out of trickplay.</param>
/// <param name="Thumbnails">Kept out of thumbnails.</param>
public sealed record FolderExclusionChange(string? Path, bool? Scan, bool? Trickplay, bool? Thumbnails);

/// <summary>A folder on the lists that keep folders out of scans, trickplay or thumbnails, and which ones.</summary>
/// <param name="Path">The folder as listed, relative to the library root.</param>
/// <param name="Scan">Kept out of scans.</param>
/// <param name="Trickplay">Kept out of trickplay.</param>
/// <param name="Thumbnails">Kept out of thumbnails.</param>
/// <param name="Exists">The folder is on the disk (a folder renamed or deleted outside SFE stays listed until
/// removed).</param>
public sealed record ExcludedFolder(string Path, bool Scan, bool Trickplay, bool Thumbnails, bool Exists);
