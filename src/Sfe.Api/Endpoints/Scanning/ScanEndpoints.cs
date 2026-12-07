using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Scanning;

/// <summary>
/// Scans and the index (<c>api/scan</c>, <c>api/index</c>): started, followed, folders removed from the index or kept
/// out of it.
/// </summary>
public static partial class ScanEndpoints
{
    private const string StartScanDescription = """
        Folders excluded from scans (`Scan:ExcludedFolders`) are skipped and what the index has of them stays
        as it is; a folder excluded itself, or inside an excluded one, is refused (400).
        """;

    private const string RemoveFolderFromIndexDescription = """
        Tagged files are kept as missing files with their tags (unless relinking is off): scanning the folder
        again gives the tags back. With `exclude=true` the folder is also added to `Scan:ExcludedFolders`, so
        that scans of its parents skip it (not for the library root). 409 while a scan runs.
        """;

    private const string SetFolderExclusionsDescription = """
        Changes the space's `Scan:ExcludedFolders`, `Trickplay:ExcludedFolders` and
        `Thumbnails:ExcludedFolders`. A folder no longer on the disk can only be taken off them. What is already
        indexed or made stays: scans keep the folder's index rows as they are. A folder excluded through a
        listed parent can only be let in again by taking the parent off the list (400). Answers what the folder
        is kept out of afterwards.
        """;

    /// <summary>Maps the scan routes.</summary>
    public static RouteGroupBuilder MapScanEndpoints(this RouteGroupBuilder api)
    {
        MapScan(api);
        MapIndex(api);
        return api;
    }

    /// <summary>The routes under <c>/scan</c>.</summary>
    private static void MapScan(RouteGroupBuilder api)
    {
        var scan = api.MapGroup("/scan").WithTags("Index");

        scan.MapGet("/", ScanStatusOfAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("the folders scanned are left out when the subject doesn't see them")
            .WithName("GetScanStatus")
            .WithSummary("Progress of the current or last index scan.");

        scan.MapPost("/", StartAsync)
            .RequireRight(Rights.Scan)
            .FolderScoped("index.scan at the folder")
            .FolderScoped("index.scan at the folder")
            .WithName("StartScan")
            .WithSummary("Starts indexing a folder recursively in the background.")
            .WithDescription(StartScanDescription);

        scan.MapDelete("/", (ScanCoordinator coordinator) =>
                coordinator.Cancel()
                    ? Results.Accepted(ApiRoutes.Location("scan"), coordinator.Status)
                    : Results.Conflict(coordinator.Status)
            )
            .RequireRight(Rights.Scan)
            .WithName("CancelScan")
            .WithSummary("Cancels the running scan.");
    }

    /// <summary>The routes under <c>/index</c>.</summary>
    private static void MapIndex(RouteGroupBuilder api)
    {
        var index = api.MapGroup("/index").WithTags("Index");

        index
            .MapGet("/folder", GetFolderAsync)
            .RequireRight(Rights.RemoveFromIndex)
            .FolderScoped("index.remove at the folder and everywhere below it")
            .FolderScoped("index.remove at the folder and everywhere below it")
            .WithName("GetIndexedFolder")
            .WithSummary(
                "What the index holds of a folder and its sub-folders: counts of folders, files and tagged files."
            );

        index
            .MapDelete("/folder", RemoveFolderAsync)
            .RequireRight(Rights.RemoveFromIndex)
            .FolderScoped("index.remove at the folder and everywhere below it")
            .FolderScoped("index.remove at the folder and everywhere below it")
            .WithName("RemoveFolderFromIndex")
            .WithSummary("Removes a folder and its sub-folders from the index; the files stay on the disk.")
            .WithDescription(RemoveFolderFromIndexDescription);

        index
            .MapGet("/exclusions", ListExclusionsAsync)
            .RequireRight(Rights.ExcludeFolders)
            .FolderScoped("only the folders the subject sees")
            .WithName("GetFolderExclusions")
            .WithSummary("The folders kept out of scans, trickplay or thumbnails in the space, with which of them.");

        index
            .MapPut("/exclusions", SetExclusions)
            .RequireRight(Rights.ExcludeFolders)
            .FolderScoped("index.exclude at the folder")
            .WithName("SetFolderExclusions")
            .WithSummary(
                "Keeps a folder (with its sub-folders) out of scans, trickplay or thumbnails, or lets them in again."
            )
            .WithDescription(SetFolderExclusionsDescription);
    }

    /// <summary>The scan's progress; the folders it is on are left out for a subject that doesn't see them.</summary>
    private static async Task<Ok<ScanStatus>> ScanStatusOfAsync(
        ScanCoordinator coordinator,
        LibraryPaths paths,
        CurrentAccess current
    )
    {
        var status = coordinator.Status;
        var state = await current.GetAsync();
        if (state.Access.FolderPolicy.IsUnrestricted)
            return TypedResults.Ok(status);
        return TypedResults.Ok(
            status with
            {
                Path = status.Path is { } scanned && state.At(paths, scanned) is { IsVisible: true } ? scanned : null,
                CurrentDirectory =
                    status.CurrentDirectory is { } directory && state.Sees(paths, directory) ? directory : null,
            }
        );
    }

    /// <summary>
    /// Removing a tree from the index (or reading what it holds) needs the right everywhere in it: nobody empties what
    /// they can't see. An unknown or unseen path is answered as invalid.
    /// </summary>
    private static bool MayRemove(AccessState state, LibraryPaths paths, string relative) =>
        state.Check(paths, relative, Rights.RemoveFromIndex) == PathVerdict.Allowed
        && state.Access.FolderPolicy.AllowsThroughout(
            paths.TryResolve(relative, out var full) ? paths.ToRelative(full) ?? relative : relative,
            Rights.RemoveFromIndex,
            state.Access.Rights
        );

    private static async Task<Results<Ok<IndexedFolder>, ValidationProblem>> GetFolderAsync(
        [AsParameters] ScanServices services,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (_, indexer, _, paths, current, options, _) = services;
        var relative = LibraryPaths.NormalizeRelative(path);
        if (relative is null || !MayRemove(await current.GetAsync(), paths, relative))
            return InvalidPath();
        var stats = await indexer.GetStatsAsync(paths.Resolve(relative), cancellationToken);
        var excluded = options.CurrentValue.Scan.ExcludedFolders.Contains(relative, LibraryPaths.PathComparer);
        return TypedResults.Ok(
            new IndexedFolder(
                relative,
                stats.Indexed,
                stats.Directories,
                stats.Files,
                stats.TaggedFiles,
                excluded,
                stats.KeptFiles
            )
        );
    }

    private static async Task<Results<Ok<RemovedFromIndex>, Conflict<ScanStatus>, ValidationProblem>> RemoveFolderAsync(
        [AsParameters] ScanServices services,
        string? path,
        bool exclude = false,
        CancellationToken cancellationToken = default
    )
    {
        var (coordinator, _, settings, paths, current, _, _) = services;
        var relative = LibraryPaths.NormalizeRelative(path);
        if (relative is null || !MayRemove(await current.GetAsync(), paths, relative))
            return InvalidPath();
        if (await coordinator.RemoveFromIndexAsync(relative, cancellationToken) is not { } removed)
            return TypedResults.Conflict(coordinator.Status);

        // The root can't be excluded: scans would have nothing left.
        var excluded = exclude && relative.Length > 0;
        if (excluded)
            await settings.ExcludeFolderAsync(relative, cancellationToken: cancellationToken);
        return TypedResults.Ok(
            new RemovedFromIndex(
                relative,
                removed.Directories,
                removed.Files,
                removed.TaggedFiles,
                excluded,
                removed.KeptFiles
            )
        );
    }

    private static ValidationProblem InvalidPath() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["path"] = ["This is not a folder of the library."] }
        );

    private static async Task<Results<Accepted<ScanStatus>, Conflict<ScanStatus>, ValidationProblem>> StartAsync(
        ScanCoordinator coordinator,
        LibraryPaths paths,
        CurrentAccess current,
        Microsoft.Extensions.Options.IOptionsMonitor<Otools.Net.Sfe.Core.Options.SfeOptions> options,
        ScanRequest? request
    )
    {
        var path = LibraryPaths.NormalizeRelative(request?.Path);
        if (path is null || (await current.GetAsync()).Check(paths, path, Rights.Scan) != PathVerdict.Allowed)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["path"] = ["This is not a folder of the library."] }
            );
        }
        // Nothing to do there: the scan would leave it as it is.
        if (
            paths.TryResolve(path, out var full)
            && paths.ToRelative(full) is { } canonical
            && FolderExclusions.Of(options.CurrentValue).Through(ExclusionKind.Scan, canonical) is { } through
        )
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["path"] =
                    [
                        LibraryPaths.PathComparer.Equals(through, canonical)
                            ? $"“{through}” is excluded from scans: what the index has of it stays as it is."
                            : $"This folder is inside “{through}”, which is excluded from scans: "
                                + $"what the index has of it stays as it is.",
                    ],
                }
            );
        }

        return coordinator.TryStart(path)
            ? TypedResults.Accepted(ApiRoutes.Location("scan"), coordinator.Status)
            : TypedResults.Conflict(coordinator.Status);
    }
}
