using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.MovedPaths;

/// <summary>A file or folder moved: its old and new full paths, the same in the library, if a folder.</summary>
internal sealed record PathMove(string From, string To, string FromRelative, string ToRelative, bool IsFolder)
{
    /// <summary>The move of <paramref name="from"/> to <paramref name="to"/>, full paths in the library.</summary>
    public static PathMove Of(LibraryPaths paths, string from, string to, bool isFolder)
    {
        from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
        to = Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
        var fromRelative = paths.ToRelative(from)
            ?? throw new ArgumentException("Not a path of the library.", nameof(from));
        var toRelative = paths.ToRelative(to) ?? throw new ArgumentException("Not a path of the library.", nameof(to));
        return new PathMove(from, to, fromRelative, toRelative, isFolder);
    }
}
