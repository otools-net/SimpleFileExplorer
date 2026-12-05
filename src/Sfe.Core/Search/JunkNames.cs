namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// The names of temporary and junk files (<c>health:temp</c>): what systems and programs leave behind and nobody
/// opens. Each is a <c>LIKE</c> pattern over the whole name (name and extension), compared without case.
/// </summary>
public static class JunkNames
{
    /// <summary>The patterns, with <see cref="SearchPredicateBuilder.LikeEscape"/> before a literal <c>_</c>.</summary>
    public static readonly IReadOnlyList<string> Patterns =
    [
        // Temporary files, and downloads that never finished (Chrome, Firefox).
        "%.tmp",
        "%.temp",
        "%.crdownload",
        "%.part",
        // Thumbnail caches and folder settings of Windows.
        "thumbs.db",
        "ehthumbs.db",
        "desktop.ini",
        // Folder settings and resource forks macOS writes on other disks.
        ".ds\\_store",
        ".\\_%",
        // Lock files of Microsoft Office and LibreOffice, left when the program closed badly.
        "~$%",
        ".~lock.%",
    ];
}
