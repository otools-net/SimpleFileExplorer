namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// Subtitle files next to a video under the same name (<c>Film.mkv</c>: <c>Film.srt</c>, <c>Film.vtt</c>), found by
/// asking for those names: a few <c>File.Exists</c>, never a listing of the folder.
/// </summary>
public static class SidecarSubtitles
{
    private static readonly string[] Extensions = Paths.LibraryPaths.IsCaseInsensitiveFileSystem
        ? [".vtt", ".srt"]
        : [".vtt", ".srt", ".VTT", ".SRT"];

    /// <summary>
    /// The subtitle files beside the video <paramref name="relativePath"/> (at <paramref name="fullPath"/>), as paths
    /// relative to the root like it.
    /// </summary>
    public static IReadOnlyList<string> Find(string relativePath, string fullPath)
    {
        var folder = Path.GetDirectoryName(fullPath);
        if (folder is null)
            return [];
        var name = Path.GetFileNameWithoutExtension(fullPath);
        var relativeFolder = relativePath.Replace('\\', '/');
        var slash = relativeFolder.LastIndexOf('/');
        relativeFolder = slash < 0 ? string.Empty : relativeFolder[..(slash + 1)];

        List<string> found = [];
        foreach (var extension in Extensions)
        {
            var candidate = Path.Combine(folder, name + extension);
            if (File.Exists(candidate))
                found.Add(relativeFolder + OnDiskName(folder, name + extension));
        }

        return found;
    }

    /// <summary>
    /// The name as it is written on disk: a disk ignoring case finds <c>Film.SRT</c> for <c>Film.srt</c> (an exact
    /// name is one lookup there); a case-sensitive one has only the name asked.
    /// </summary>
    private static string OnDiskName(string folder, string name) =>
        Paths.LibraryPaths.IsCaseInsensitiveFileSystem
            ? Directory.EnumerateFiles(folder, name).Select(Path.GetFileName).FirstOrDefault() ?? name
            : name;
}
