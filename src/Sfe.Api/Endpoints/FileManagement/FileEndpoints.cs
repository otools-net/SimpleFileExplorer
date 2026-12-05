using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.FileManagement;

/// <summary>
/// File management (agents/docs/development/file-management-plan.md): changes to the library's files.
/// </summary>
public static partial class FileEndpoints
{
    /// <summary>The 409 problem types, which the client tells apart.</summary>
    public const string ExistsType = ProblemTypes.FileExists;

    /// <summary>The problem type of a change refused while a scan works on the folder.</summary>
    public const string ScanRunningType = ProblemTypes.ScanRunning;

    /// <summary>The problem type of a change folder rules refuse.</summary>
    public const string FolderRulesType = ProblemTypes.FolderRules;

    /// <summary>Paths one delete request may name.</summary>
    public const int MaxDeletePaths = 1000;

    /// <summary>Longest password of a zip made in the library.</summary>
    public const int MaxPasswordLength = 1024;

    /// <summary>Maps the file routes (<c>/files</c>…).</summary>
    public static RouteGroupBuilder MapFileEndpoints(this RouteGroupBuilder api)
    {
        var files = api.MapGroup("/files").WithTags("Files");
        MapItems(files);
        MapJobs(files.MapGroup("/jobs"));
        MapTrash(files.MapGroup("/trash"));
        return api;
    }

    private static readonly string CreateFileDescription = $"""
        Creates the empty file `name` in the folder `path` (never over anything: 409 `{ExistsType}` when the
        name is taken, even by an item the caller doesn't see) and indexes it. Answers the new file as listings
        show it; 400 for a name that can't be used, 404 when the folder is not there, 409 `{ScanRunningType}`
        during a scan.
        """;

    private static readonly string CreateFolderDescription = $"""
        Creates the folder `name` in the folder `path`, and indexes it at once when its parent is indexed.
        Answers the new folder as listings show it; 400 for a name that can't be used (with the reason), 404
        when the folder `path` is not there, 409 `{ExistsType}` when something of that name is (even one the
        caller doesn't see), 409 `{ScanRunningType}` while a scan runs over the folder.
        """;

    private static readonly string RenameDescription = $"""
        Renames `path` to `name` in the same folder. A case-only change (`photo.jpg` → `Photo.jpg`) is allowed
        on Windows. What SFE keeps by path follows: the index (tags), folder access rules, quick links, settings
        naming folders, schedules, thumbnails and trickplay. A folder can be renamed only by someone who may
        rename everywhere below it. Answers the renamed item; 400 for a name that can't be used, 404, 403, 409
        `{ExistsType}`, `{ScanRunningType}` or `{FolderRulesType}` (rules are set where the folder would go),
        500 when the disk refuses (a file in use, no write access).
        """;

    private static readonly string DeleteDescription = $"""
        Deletes each of `paths` (at most {MaxDeletePaths}): to the space's trash, or for good with `permanent`
        (always when `Files:DeletePermanently` is on, which then needs `files.deletePermanently`). A link is
        deleted as a link. Answers 200 with a result per path: `done` (with `trashId` when it went to the
        trash), `notFound` (also what the caller doesn't see), `forbidden`, `scanRunning`, `trashUnavailable` (a
        folder with links on another drive than the trash: delete it permanently instead), `failed` (in use, no
        write access), with a message.
        """;

    /// <summary>New files and folders, renames and deletes.</summary>
    private static void MapItems(RouteGroupBuilder files)
    {
        files
            .MapPost("/new-file", CreateFile)
            .RequireRight(Rights.CreateFiles)
            .FolderScoped("files.createFiles at the folder the new file goes in")
            .WithName("CreateFile")
            .WithSummary("Creates an empty file.")
            .WithDescription(CreateFileDescription);
        files
            .MapPost("/folders", CreateFolder)
            .RequireRight(Rights.CreateFolders)
            .FolderScoped("files.createFolders at the folder the new one goes in")
            .WithName("CreateFolder")
            .WithSummary("Creates a folder.")
            .WithDescription(CreateFolderDescription);
        files
            .MapPost("/rename", Rename)
            .RequireRight(Rights.RenameFiles)
            .FolderScoped("files.rename at the file or folder, at its parent, and everywhere below a folder")
            .WithName("RenameItem")
            .WithSummary("Renames a file or folder, in its folder.")
            .WithDescription(RenameDescription);
        files
            .MapPost("/delete", DeleteAsync)
            .RequireRight(Rights.DeleteFiles, Rights.DeletePermanently)
            .FolderScoped(
                "files.delete (files.deletePermanently to skip the trash) at each item, at its parent, "
                    + "and everywhere below a folder"
            )
            .WithName("DeleteItems")
            .WithSummary("Deletes files and folders, to the trash or for good.")
            .WithDescription(DeleteDescription);
    }

    private static async Task<Ok<DeleteResults>> DeleteAsync(
        [AsParameters] FileServices services,
        IOptionsMonitor<SfeOptions> options,
        DeleteRequest request,
        CancellationToken cancellationToken
    )
    {
        var (_, _, _, _, current, _, _, deletes) = services;
        var state = await current.GetAsync();
        var permanent = request.Permanent || options.CurrentValue.Files.DeletePermanently;
        var right = permanent ? Rights.DeletePermanently : Rights.DeleteFiles;
        var results = new List<DeletedItem>();
        foreach (var path in (request.Paths ?? []).Distinct(StringComparer.Ordinal).Take(MaxDeletePaths))
        {
            if (DeleteVerdict(services, state, path, right) is { } refused)
            {
                results.Add(new DeletedItem(path, refused));
                continue;
            }
            var result = await deletes.DeleteAsync(path, permanent, Actor(state), cancellationToken);
            results.Add(new DeletedItem(path, result.Status, result.Message, result.TrashId));
        }
        return TypedResults.Ok(new DeleteResults(results, permanent));
    }

    /// <summary>
    /// Why the caller may not delete <paramref name="path"/> (with the right named); null when they may.
    /// </summary>
    private static FileOperationStatus? DeleteVerdict(
        FileServices services,
        AccessState state,
        string? path,
        string right
    )
    {
        var (_, paths, serverFiles, workFolder, _, loggers, _, _) = services;
        if (state.Check(paths, path, right) is var verdict and not PathVerdict.Allowed)
        {
            Refused(verdict, new(state, path, "delete"), paths, loggers);
            return verdict == PathVerdict.NotFound ? FileOperationStatus.NotFound : FileOperationStatus.Forbidden;
        }
        if (!paths.TryResolve(path, out var full) || paths.ToRelative(full) is not { Length: > 0 } canonical)
            return FileOperationStatus.NotFound;
        if (ProtectedFromWrites(full, serverFiles, workFolder))
        {
            Refused(PathVerdict.NotFound, new(state, path, "delete"), paths, loggers, protectedPlace: true);
            return FileOperationStatus.NotFound;
        }
        if (state.Check(paths, ParentOf(canonical), right) != PathVerdict.Allowed)
            return FileOperationStatus.Forbidden;
        return
            Directory.Exists(full) && !state.Access.FolderPolicy.AllowsThroughout(canonical, right, state.Access.Rights)
            ? FileOperationStatus.Forbidden
            : null;
    }

    private static async Task<
        Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult>
    > CreateFile(
        [AsParameters] FileServices services,
        [AsParameters] ItemIndex index,
        CreateFileRequest request,
        CancellationToken cancellationToken
    )
    {
        var (operations, paths, serverFiles, workFolder, current, loggers, _, _) = services;
        var state = await current.GetAsync();
        if (state.Check(paths, request.Path, Rights.CreateFiles) is var verdict and not PathVerdict.Allowed)
            return Refused(verdict, new(state, request.Path, "create a file in"), paths, loggers);
        if (paths.TryResolve(request.Path, out var folder) && ProtectedFromWrites(folder, serverFiles, workFolder))
        {
            return Refused(
                PathVerdict.NotFound,
                new(state, request.Path, "create a file in"),
                paths,
                loggers,
                protectedPlace: true
            );
        }

        return await ResultAsync(
            await operations.CreateFileAsync(request.Path, request.Name, Actor(state), cancellationToken),
            index,
            cancellationToken
        );
    }

    private static async Task<
        Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult>
    > CreateFolder(
        [AsParameters] FileServices services,
        [AsParameters] ItemIndex index,
        CreateFolderRequest request,
        CancellationToken cancellationToken
    )
    {
        var (operations, paths, serverFiles, workFolder, current, loggers, _, _) = services;
        var state = await current.GetAsync();
        if (state.Check(paths, request.Path, Rights.CreateFolders) is var verdict and not PathVerdict.Allowed)
            return Refused(verdict, new(state, request.Path, "create a folder in"), paths, loggers);
        if (paths.TryResolve(request.Path, out var folder) && ProtectedFromWrites(folder, serverFiles, workFolder))
        {
            return Refused(
                PathVerdict.NotFound,
                new(state, request.Path, "create a folder in"),
                paths,
                loggers,
                protectedPlace: true
            );
        }

        return await ResultAsync(
            await operations.CreateFolderAsync(request.Path, request.Name, Actor(state), cancellationToken),
            index,
            cancellationToken
        );
    }

    private static async Task<
        Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult>
    > Rename(
        [AsParameters] FileServices services,
        [AsParameters] ItemIndex index,
        RenameRequest request,
        CancellationToken cancellationToken
    )
    {
        var (_, paths, serverFiles, workFolder, current, loggers, renames, _) = services;
        var state = await current.GetAsync();
        if (state.Check(paths, request.Path, Rights.RenameFiles) is var verdict and not PathVerdict.Allowed)
            return Refused(verdict, new(state, request.Path, "rename"), paths, loggers);
        // Renaming changes the folder's list of names too; a folder carries everything below it, which must all be the
        // caller's to change (nobody renames away what they can't see or change).
        if (paths.TryResolve(request.Path, out var full) && paths.ToRelative(full) is { Length: > 0 } canonical)
        {
            if (
                ProtectedFromWrites(full, serverFiles, workFolder)
                || ProtectedFromWrites(Path.GetDirectoryName(full)!, serverFiles, workFolder)
            )
            {
                return Refused(
                    PathVerdict.NotFound,
                    new(state, request.Path, "rename"),
                    paths,
                    loggers,
                    protectedPlace: true
                );
            }

            if (state.Check(paths, ParentOf(canonical), Rights.RenameFiles) != PathVerdict.Allowed)
                return TypedResults.Forbid();
            if (
                Directory.Exists(full)
                && !state.Access.FolderPolicy.AllowsThroughout(canonical, Rights.RenameFiles, state.Access.Rights)
            )
            {
                return TypedResults.Problem(
                    "Some folders inside it are not yours to change: it can't be renamed.",
                    statusCode: StatusCodes.Status403Forbidden
                );
            }
        }

        return await ResultAsync(
            await renames.RenameAsync(request.Path, request.Name, Actor(state), cancellationToken),
            index,
            cancellationToken
        );
    }

    internal static async Task<
        Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult>
    > ResultAsync(FileOperationResult result, ItemIndex index, CancellationToken cancellationToken) =>
        result.Status switch
        {
            // With its tags, rating, the asker's favourite and whether the index has it, as listings show it.
            FileOperationStatus.Done => TypedResults.Ok(await index.AttachAsync(result.Item!, cancellationToken)),
            FileOperationStatus.NotFound => TypedResults.NotFound(),
            FileOperationStatus.Invalid => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["name"] = [result.Message!] }
            ),
            FileOperationStatus.Exists => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: ExistsType
            ),
            FileOperationStatus.ScanRunning => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: ScanRunningType
            ),
            FileOperationStatus.Conflict => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: FolderRulesType
            ),
            // Not a 409: the client takes those as answers carrying the current state.
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };

    /// <summary>
    /// The answer to a request about a place the caller may not change (403) or doesn't see (404). An attempt on a
    /// place that is there but hidden from the caller (the page never offers it), or on the server's own files through
    /// a link, is logged as a security warning.
    /// </summary>
    internal static Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult> Refused(
        PathVerdict verdict,
        RefusedAttempt attempt,
        LibraryPaths paths,
        ILoggerFactory loggers,
        bool protectedPlace = false
    )
    {
        var (state, path, action) = attempt;
        if (verdict == PathVerdict.Forbidden)
            return TypedResults.Forbid();
        if (protectedPlace || (paths.TryResolve(path, out var full) && (Directory.Exists(full) || File.Exists(full))))
        {
            loggers
                .CreateLogger(typeof(FileEndpoints))
                .LogSecurityWarning(
                    "{User} was refused to {Action} “{Path}”: {Why}",
                    state.User?.UserName ?? "A visitor",
                    action,
                    path,
                    protectedPlace
                        ? "it leads to the server's own files, or out of the library through a link"
                        : "a folder they may not see"
                );
        }

        return TypedResults.NotFound();
    }

    /// <summary>
    /// <c>full</c> must not be created, changed, renamed, moved away or deleted: it is
    /// <see cref="Protected"/>, or it really is outside the library while links leaving it are read only
    /// (<see cref="LibraryLinks"/>).
    /// </summary>
    /// <summary>
    /// What a write refused by <see cref="ProtectedFromWrites"/> says where the place itself is no secret.
    /// </summary>
    internal const string ReadOnlyThroughLink =
        "It is behind a link leaving the library, which is read-only on this server.";

    internal static bool ProtectedFromWrites(string full, ServerFiles serverFiles, WorkFolder workFolder)
    {
        if (Protected(full, serverFiles, workFolder))
            return true;
        try
        {
            return serverFiles.Links.RefusesWrite(workFolder.Library, full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Where it leads cannot be told: not written.
            return true;
        }
    }

    /// <summary>
    /// <paramref name="full"/> really is (through a folder link) among the server's own files or SFE's work folder:
    /// a link made in the library must never become a way to write keys, settings or the trash.
    /// </summary>
    internal static bool Protected(string full, ServerFiles serverFiles, WorkFolder workFolder)
    {
        try
        {
            return serverFiles.Contains(full) || workFolder.Contains(LibraryPaths.RealPath(full));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    internal static FileActor Actor(AccessState state) =>
        new(state.User?.Id, state.User is { } user ? user.DisplayName ?? user.UserName : "A visitor");

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;
}
