using System.Diagnostics.CodeAnalysis;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.FileChanges;

/// <summary>A file or folder of the library: its full path, its path in the library, whether a folder.</summary>
internal sealed record ExistingItem(string Full, string Canonical, bool IsFolder)
{
    /// <summary>The file or folder at <paramref name="path"/>, there now; never the root.</summary>
    internal static bool TryFind(LibraryPaths paths, string? path, [NotNullWhen(true)] out ExistingItem? existing)
    {
        existing = null;
        if (
            LibraryPaths.NormalizeRelative(path) is not { Length: > 0 } relative
            || !paths.TryResolve(relative, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
        )
        {
            return false;
        }

        var isFolder = Directory.Exists(full);
        if (!isFolder && !File.Exists(full))
            return false;
        existing = new ExistingItem(full, canonical, isFolder);
        return true;
    }
}
