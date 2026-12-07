using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Playlists;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// The entries of a playlist with the files they point to: a few checks per entry (where it points, whether the file
/// is there and the caller may open it), never a listing of a folder.
/// </summary>
internal sealed class PlaylistEntryReader(PlaylistServices services, AccessState state)
{
    public const string Found = "found";
    public const string Missing = "missing";
    public const string Web = "web";

    /// <summary>
    /// Each line of the playlist in <paramref name="folder"/>, with its file when the caller may open it.
    /// </summary>
    public List<PlaylistEntry> Read(IReadOnlyList<PlaylistLine> lines, string folder) =>
        [.. lines.Select(line => Entry(line, folder))];

    private PlaylistEntry Entry(PlaylistLine line, string folder)
    {
        var target = PlaylistLocations.Resolve(line.Location, folder, services.Paths);
        var entry = new PlaylistEntry(line.Location, line.Title, line.Duration, Missing, null);
        if (target.Kind == PlaylistTargetKind.Web)
            return entry with { State = Web };
        return target.Path is { } path && Item(path) is { } item ? entry with { State = Found, Item = item } : entry;
    }

    /// <summary>
    /// The file at <paramref name="path"/> as listings show it; null when the caller may not open it.
    /// </summary>
    private LibraryItem? Item(string path)
    {
        var paths = services.Paths;
        if (
            !paths.TryResolve(path, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
            || !File.Exists(full)
            || FileEndpoints.Protected(full, services.ServerFiles, services.Work)
            || state.Check(paths, canonical, Rights.ViewFiles) != PathVerdict.Allowed
        )
        {
            return null;
        }
        return services.Browser.ToItem(new FileInfo(full));
    }
}
