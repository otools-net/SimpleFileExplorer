using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.Playlists;

/// <summary>
/// Where the entries of a playlist point in the library (agents/docs/features/playlists.md). A relative path is read
/// from the playlist's folder, with <c>/</c> or <c>\</c> between its parts (playlists made on Windows use
/// <c>\</c>), and may not climb out of the library. An absolute path, or a <c>file:</c> URI, counts when it falls
/// inside the library's folder on this server: a playlist made on this server (or a copy of it) keeps working, one
/// made on another computer points outside. A web address is never followed.
/// </summary>
public static partial class PlaylistLocations
{
    /// <summary>
    /// Where <paramref name="location"/>, read from a playlist in <paramref name="playlistFolder"/>, points.
    /// </summary>
    public static PlaylistTarget Resolve(string location, string playlistFolder, LibraryPaths paths)
    {
        if (location.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return FromFileUri(location, paths);
        if (WebAddress().IsMatch(location))
            return PlaylistTarget.Web;
        if (IsAbsolute(location))
            return FromAbsolute(location, paths);
        return FromRelative(location, playlistFolder);
    }

    /// <summary>A scheme of two letters or more and <c>:</c> (<c>C:</c> is a drive).</summary>
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]+:")]
    private static partial Regex WebAddress();

    [GeneratedRegex(@"^[A-Za-z]:[\\/]")]
    private static partial Regex WindowsDrive();

    private static bool IsAbsolute(string location) =>
        location.StartsWith('/') || location.StartsWith('\\') || WindowsDrive().IsMatch(location);

    private static PlaylistTarget FromFileUri(string location, LibraryPaths paths) =>
        Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.IsFile
            ? FromAbsolute(uri.LocalPath, paths)
            : PlaylistTarget.Outside;

    /// <summary>
    /// A path of this server's kind only: a drive or a share on Windows, <c>/</c> elsewhere (a Windows path read on
    /// Linux, or the reverse, was written on another computer).
    /// </summary>
    private static PlaylistTarget FromAbsolute(string path, LibraryPaths paths)
    {
        var windowsPath = WindowsDrive().IsMatch(path) || path.StartsWith(@"\\", StringComparison.Ordinal);
        if (windowsPath != OperatingSystem.IsWindows())
            return PlaylistTarget.Outside;
        string? relative;
        try
        {
            relative = paths.ToRelative(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return PlaylistTarget.Outside;
        }
        return relative is { Length: > 0 } && !LibraryPaths.IsWorkFolderRelative(relative)
            ? new PlaylistTarget(PlaylistTargetKind.Library, relative)
            : PlaylistTarget.Outside;
    }

    private static PlaylistTarget FromRelative(string location, string playlistFolder)
    {
        var parts = playlistFolder.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (var part in location.Split('/', '\\'))
        {
            if (part is "" or ".")
                continue;
            if (part == "..")
            {
                if (parts.Count == 0)
                    return PlaylistTarget.Outside;
                parts.RemoveAt(parts.Count - 1);
                continue;
            }
            parts.Add(part);
        }
        var relative = string.Join('/', parts);
        return relative.Length > 0 && !LibraryPaths.IsWorkFolderRelative(relative)
            ? new PlaylistTarget(PlaylistTargetKind.Library, relative)
            : PlaylistTarget.Outside;
    }
}
