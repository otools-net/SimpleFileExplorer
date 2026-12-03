namespace Otools.Net.Sfe.Core.Files.TrashBin;

/// <summary>A file or folder in the trash, as the trash page lists it.</summary>
/// <param name="Id">The trash entry.</param>
/// <param name="Path">Where it was, relative to the library root.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsFolder">A folder, not a file.</param>
/// <param name="Size">Bytes as the index knew them; null when it was not indexed.</param>
/// <param name="Files">Files of a folder, as the index knew them; null for a file or a folder not
/// indexed.</param>
/// <param name="DeletedAt">When it was moved to the trash.</param>
/// <param name="DeletedBy">The name of who did it.</param>
/// <param name="DeletedById">Their account; null when nobody was signed in.</param>
/// <param name="HasRules">A folder that had folder access rules (kept in the entry): its access isn't the
/// parent's.</param>
/// <param name="PreviousVersion">A copy of a file's content before it was saved over (the file is still where it
/// was).</param>
public sealed record TrashItem(
    int Id,
    string Path,
    string Name,
    bool IsFolder,
    long? Size,
    int? Files,
    DateTimeOffset DeletedAt,
    string? DeletedBy,
    int? DeletedById,
    bool HasRules = false,
    bool PreviousVersion = false
);
