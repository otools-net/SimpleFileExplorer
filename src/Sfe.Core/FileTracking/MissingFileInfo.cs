using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Id">The missing file's id.</param>
/// <param name="Path">Where the file was, relative to the library (absolute when outside it).</param>
/// <param name="Name">Its name.</param>
/// <param name="Size">Its size when last indexed, in bytes.</param>
/// <param name="Modified">Its date when last indexed.</param>
/// <param name="MissingSince">When the scan found it gone.</param>
/// <param name="Tags">The tags it had, given to the file it is relinked to.</param>
/// <param name="Candidates">Indexed files that may be it, same name first.</param>
public sealed record MissingFileInfo(
    int Id,
    string Path,
    string Name,
    long Size,
    DateTimeOffset Modified,
    DateTimeOffset MissingSince,
    IReadOnlyList<TagSummary> Tags,
    IReadOnlyList<LibraryItem> Candidates
);
