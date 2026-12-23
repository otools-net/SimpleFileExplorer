using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>
/// What one reader may see of the lines of the activity, checked as they are read (rights change; lines stay): the
/// line's folder decides (as a listing would, with where links really lead); the folder it came from is told only when
/// seen; a tag only with <c>tags.view</c> there; names of folders hidden by rules left out, and then a line of folders
/// counts only those named (it can't tell which of the others are hidden). One look per folder per request.
/// </summary>
internal sealed class ActivityViews(AccessState state, LibraryPaths paths)
{
    private readonly Dictionary<string, bool> _seen = new(LibraryPaths.PathComparer);

    /// <summary>A line seen, with its account's id for its name; null when the reader may not see it.</summary>
    public SeenLine? View(ActivityEntry entry)
    {
        if (paths.ToRelative(entry.Folder) is not { } folder || !Sees(folder))
            return null;
        if (entry.Kind == ActivityKind.Tagged && state.At(paths, folder)?.Has(Rights.ViewTags) != true)
            return null;
        var names = ActivityNames.Read(entry.Names);
        var count = entry.Count;
        if (entry.Folders && HidesFoldersIn(folder))
        {
            names = [.. names.Where(name => ShowsName(folder, name))];
            count = names.Count;
        }
        if (count == 0)
            return null;
        var line = new ActivityLine(
            entry.Id,
            entry.Kind,
            folder,
            FromOf(entry),
            entry.Actor,
            null,
            entry.ActorId is { } id && id == state.User?.Id,
            count,
            entry.Folders,
            names,
            DetailOf(entry, folder),
            new DateTimeOffset(DateTime.SpecifyKind(entry.At, DateTimeKind.Utc))
        );
        return new SeenLine(entry.ActorId, line);
    }

    private string? FromOf(ActivityEntry entry) =>
        entry.FromFolder is { } from && paths.ToRelative(from) is { } relative && Sees(relative) ? relative : null;

    /// <summary>The tag, or a renamed item's old name when the reader could see it there.</summary>
    private string? DetailOf(ActivityEntry entry, string folder) =>
        entry.Kind != ActivityKind.Renamed || !entry.Folders || entry.Detail is not { } old || ShowsName(folder, old)
            ? entry.Detail
            : null;

    private bool Sees(string folder)
    {
        if (!_seen.TryGetValue(folder, out var seen))
            _seen[folder] = seen = state.Sees(paths, folder);
        return seen;
    }

    /// <summary>Rules hide folders inside <paramref name="folder"/> from the reader.</summary>
    private bool HidesFoldersIn(string folder) =>
        !state.Access.FolderPolicy.IsUnrestricted
        && state
            .Access.FolderPolicy.ChildrenWithRules(folder, state.Access.Rights)
            .Values.Any(access => !access.IsVisible);

    /// <summary>
    /// The item named <paramref name="name"/> in <paramref name="folder"/> is one the reader may see.
    /// </summary>
    private bool ShowsName(string folder, string name) =>
        state.Access.At(folder.Length == 0 ? name : $"{folder}/{name}").IsVisible;
}
