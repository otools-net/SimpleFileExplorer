using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The places a WebDAV address names in a space (agents/docs/features/webdav-server.md, §3), with every check of a
/// path: <see cref="LibraryPaths.TryResolve"/> (the work folder, trailing dots, 8.3 names, alternate streams), the
/// server's own files and the work folder where links really lead (<see cref="FileEndpoints.Protected"/>), the items
/// being written (<c>.sfe-partial</c>, <c>.sfe-tmp</c>), and the folder rules where the path is and where it really
/// leads. Whatever the request may not see answers as missing.
/// </summary>
public static class DavPlaces
{
    /// <summary>The ending of SFE's temporary files (a save being written, a version being made).</summary>
    public const string TemporarySuffix = ".sfe-tmp";

    /// <summary>A name SFE uses while it writes an item: never shown, read or written through WebDAV.</summary>
    public static bool IsBeingWritten(string name) =>
        LibraryPaths.IsPartial(name) || name.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The place of <paramref name="segments"/> in <paramref name="space"/> when it exists and the request may see it
    /// (a folder it only passes through counts); null otherwise.
    /// </summary>
    public static DavPlace? Find(DavSpace space, IReadOnlyList<string> segments, ServerFiles serverFiles)
    {
        if (segments.Any(IsBeingWritten) || (segments.Count > 0 && DavMacFiles.Discards(space, segments[^1])))
            return null;
        var paths = space.Paths;
        if (!paths.TryResolve(string.Join('/', segments), out var full) || paths.ToRelative(full) is not { } relative)
            return null;
        FileSystemInfo info = Directory.Exists(full) ? new DirectoryInfo(full) : new FileInfo(full);
        if (!info.Exists || FileEndpoints.Protected(full, serverFiles, space.Work))
            return null;
        if (space.State.At(paths, relative) is not { } access)
            return null;
        var seen = info is DirectoryInfo ? access.IsVisible : access.Has(Rights.Browse);
        return seen ? new DavPlace(relative, info, access) : null;
    }
}
