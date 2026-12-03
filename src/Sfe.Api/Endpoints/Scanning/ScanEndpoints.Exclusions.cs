using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Scanning;

/// <summary>The folders kept out of scans, trickplay or thumbnails (<c>api/index/exclusions</c>).</summary>
public static partial class ScanEndpoints
{
    private static async Task<Ok<IReadOnlyList<ExcludedFolder>>> ListExclusionsAsync(
        LibraryPaths paths,
        CurrentAccess current,
        IOptionsMonitor<SfeOptions> options
    )
    {
        var state = await current.GetAsync();
        var exclusions = FolderExclusions.Of(options.CurrentValue);
        IReadOnlyList<ExcludedFolder> folders =
        [
            .. exclusions
                .Folders()
                .Where(folder => state.Check(paths, folder, Rights.ExcludeFolders) != PathVerdict.NotFound)
                .Select(folder => new ExcludedFolder(
                    folder,
                    exclusions.Lists(ExclusionKind.Scan, folder),
                    exclusions.Lists(ExclusionKind.Trickplay, folder),
                    exclusions.Lists(ExclusionKind.Thumbnails, folder),
                    paths.TryResolve(folder, out var full) && Directory.Exists(full)
                )),
        ];
        return TypedResults.Ok(folders);
    }

    private static async Task<
        Results<Ok<FolderExclusionState>, ValidationProblem, NotFound, ForbidHttpResult>
    > SetExclusions(
        [AsParameters] ScanServices services,
        FolderExclusionChange change,
        CancellationToken cancellationToken
    )
    {
        var (_, _, settings, paths, current, options, loggerFactory) = services;
        var relative = LibraryPaths.NormalizeRelative(change.Path);
        if (relative is null)
            return InvalidPath();
        var verdict = (await current.GetAsync()).Check(paths, relative, Rights.ExcludeFolders);
        if (verdict == PathVerdict.Forbidden)
            return TypedResults.Forbid();
        if (
            verdict != PathVerdict.Allowed
            || !paths.TryResolve(relative, out var full)
            || paths.ToRelative(full) is not { } folder
            || !MayChangeExclusions(full, folder, change, options.CurrentValue)
        )
        {
            return TypedResults.NotFound();
        }

        if (folder.Length == 0)
            return Problem("path", "The library itself can't be excluded: exclude some of its folders.");

        var asked = AskedExclusions(change);
        if (ExcludedThroughParent(FolderExclusions.Of(options.CurrentValue), folder, asked) is { } throughParent)
            return throughParent;

        var keys = await settings.SetExclusionsAsync(folder, asked, cancellationToken: cancellationToken);
        var after = FolderExclusions.Of(options.CurrentValue).At(folder);
        if (LockedExclusions(after, asked) is { } locked)
            return locked;

        if (keys.Count > 0)
        {
            loggerFactory
                .CreateLogger(typeof(ScanEndpoints))
                .LogInformation(
                    "Folder exclusions of {Folder} changed: {Changes}",
                    folder,
                    string.Join(", ", asked.Select(a => $"{a.Key} {(a.Value ? "excluded" : "included")}"))
                );
        }

        return TypedResults.Ok(after);
    }

    /// <summary>
    /// Whether the lists may change for <paramref name="folder"/>: a folder gone from the disk can still be taken off
    /// them, not put on them.
    /// </summary>
    private static bool MayChangeExclusions(
        string full,
        string folder,
        FolderExclusionChange change,
        SfeOptions options
    )
    {
        if (Directory.Exists(full))
            return true;
        var removing = new[] { change.Scan, change.Trickplay, change.Thumbnails }.All(v => v is null or false);
        return removing
            && !File.Exists(full)
            && FolderExclusions.Of(options).Folders().Contains(folder, LibraryPaths.PathComparer);
    }

    /// <summary>The lists <paramref name="change"/> names, each with whether the folder is to be on it.</summary>
    private static Dictionary<ExclusionKind, bool> AskedExclusions(FolderExclusionChange change)
    {
        var asked = new Dictionary<ExclusionKind, bool>();
        foreach (
            var (kind, value) in new[]
            {
                (ExclusionKind.Scan, change.Scan),
                (ExclusionKind.Trickplay, change.Trickplay),
                (ExclusionKind.Thumbnails, change.Thumbnails),
            }
        )
        {
            if (value is { } excluded)
                asked[kind] = excluded;
        }

        return asked;
    }

    /// <summary>
    /// A folder to let in again that a listed parent keeps out (400): its parent must come off the list.
    /// </summary>
    private static ValidationProblem? ExcludedThroughParent(
        FolderExclusions before,
        string folder,
        Dictionary<ExclusionKind, bool> asked
    )
    {
        foreach (var (kind, excluded) in asked)
        {
            if (
                !excluded
                && before.Through(kind, folder) is { } parent
                && !LibraryPaths.PathComparer.Equals(parent, folder)
            )
            {
                return Problem(
                    KeyOf(kind),
                    $"Excluded through “{parent}”: take that folder off the list to let this one in again."
                );
            }
        }

        return null;
    }

    /// <summary>A change that didn't take: a list set by the server's configuration (Sfe:Locked) (400).</summary>
    private static ValidationProblem? LockedExclusions(
        FolderExclusionState after,
        Dictionary<ExclusionKind, bool> asked
    )
    {
        foreach (var (kind, excluded) in asked)
        {
            if ((after.Of(kind) is not null) != excluded)
            {
                return Problem(
                    KeyOf(kind),
                    "This list is set by the server's configuration: it can't be changed here."
                );
            }
        }

        return null;
    }

    private static string KeyOf(ExclusionKind kind) => kind.ToString().ToLowerInvariant();

    private static ValidationProblem Problem(string key, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [key] = [message] });
}
