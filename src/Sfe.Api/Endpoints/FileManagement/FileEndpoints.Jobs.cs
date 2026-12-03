using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.FileManagement;

/// <summary>Moves, copies, extractions and compressions as jobs: checked, started, followed, answered.</summary>
public static partial class FileEndpoints
{
    private static readonly string StartJobDescription = $"""
        Starts a job and answers its first state (202). `conflicts` says what to do when the target holds an
        item of the same name: `ask` (the job waits: `GET` shows the `conflict`, `POST /answer` replies),
        `replace` (needs the right to delete there: the replaced item goes to the trash), `skip`, `keepBoth`
        (` (2)` added), `merge` (a folder meeting a folder goes into it, each name they share asked; other
        clashes asked; the result has `merged`). Moves keep tags, folder rules (`keepAccess` pins each
        group's current access), quick links and caches; copies never follow links, leave out folders the caller
        may not see, and get the tags of their originals with `keepTags`. Results per item in `results`.
        """;

    private static readonly string CompressDescription = $"""
        Starts a compression job and answers its first state (202), followed as moves and copies are. `paths` (1
        to {Archives.MaxItems:N0}), `target` the folder the zip goes into, `name` (`.zip` added; default: the
        only item's name, else their folder's), `level` 0 (stored) to 9 (default 6), `skipCompressed` (default
        true: pictures, videos, archives… stored whatever the level), `password` (AES-256; the names stay
        readable). What the caller may not see is left out silently, links and folders they may not download are
        named in `{Archives.LeftOutEntry}`. One compression at a time on the server
        (`Files:Archives:CompressJobs`). A name taken in the target is asked as `conflicts` says. Its result
        tells the ratio achieved.
        """;

    private const string CheckMoveDescription =
        "Each group, and each account with rules, that would see or change more of a moved folder than now: "
        + "the client asks for a confirmation (and offers to keep the current access) "
        + "before starting the move.";

    /// <summary>Moves, copies and compressions in the background, and the caller's jobs.</summary>
    private static void MapJobs(RouteGroupBuilder jobs)
    {
        jobs.MapPost("/check", CheckMoveAsync)
            .RequireRight(Rights.MoveFiles)
            .FolderScoped("only the folders the caller may move, seen by their rules")
            .WithName("CheckMove")
            .WithSummary("Who would gain access to folders if they moved there.")
            .WithDescription(CheckMoveDescription);
        jobs.MapPost("", StartJobAsync)
            .RequireRight(Rights.MoveFiles, Rights.CopyFiles)
            .FolderScoped(
                "files.move at each item, its parent, below a folder and at the target; files.copy at the target, "
                    + "files.view at what is copied (checked again at each item as the job runs)"
            )
            .WithName("StartFileJob")
            .WithSummary("Moves or copies files and folders, in the background.")
            .WithDescription(StartJobDescription);
        jobs.MapPost("/compress", CompressAsync)
            .RequireRight(Rights.CompressFiles)
            .FolderScoped(
                "files.view and files.download at each item (the folders inside checked as they are walked), "
                    + "files.compress at the target"
            )
            .WithName("CompressFiles")
            .WithSummary("Compresses files and folders into one zip in a folder of the library, in the background.")
            .WithDescription(CompressDescription);
        MapJobAnswers(jobs);
    }

    /// <summary>A job of the caller's: listed, followed, answered, cancelled.</summary>
    private static void MapJobAnswers(RouteGroupBuilder jobs)
    {
        jobs.MapGet("", ListJobsAsync)
            .RequireRight(Rights.MoveFiles, Rights.CopyFiles, Rights.ExtractFiles, Rights.CompressFiles)
            .NotLibraryPaths()
            .WithName("ListFileJobs")
            .WithSummary("The caller's moves, copies and extractions, running and recent.");
        jobs.MapGet("/{id:int}", GetJobAsync)
            .RequireRight(Rights.MoveFiles, Rights.CopyFiles, Rights.ExtractFiles, Rights.CompressFiles)
            .NotLibraryPaths()
            .WithName("GetFileJob")
            .WithSummary("One of the caller's moves or copies.");
        jobs.MapPost("/{id:int}/answer", AnswerJobAsync)
            .RequireRight(Rights.MoveFiles, Rights.CopyFiles, Rights.ExtractFiles, Rights.CompressFiles)
            .NotLibraryPaths()
            .WithName("AnswerFileJob")
            .WithSummary(
                "Answers a job's question about a name clash (`forAll`: the same for the next ones of its kind, two "
                    + "folders that may merge or the others; `merge` only when `canMerge`)."
            );
        jobs.MapPost("/{id:int}/cancel", CancelJobAsync)
            .RequireRight(Rights.MoveFiles, Rights.CopyFiles, Rights.ExtractFiles, Rights.CompressFiles)
            .NotLibraryPaths()
            .WithName("CancelFileJob")
            .WithSummary("Stops a move or copy: what is done stays, nothing half copied does.");
    }

    private static async Task<Results<Ok<MoveCheck>, ValidationProblem>> CheckMoveAsync(
        [AsParameters] FileJobServices services,
        FolderRuleService rules,
        MoveCheckRequest request,
        CancellationToken cancellationToken
    )
    {
        var (_, accounts, _, paths, _, _, current) = services;
        var state = await current.GetAsync();
        if (
            state.Tenant is not { } tenant
            || !paths.TryResolve(request.Target, out var targetFull)
            || paths.ToRelative(targetFull) is not { } target
        )
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["target"] = ["Not a folder of the library."] }
            );
        }

        var groups = (await accounts.GetGroupsAsync(tenant.Id, cancellationToken)).ToDictionary(g => g.Id);
        var gains = new List<AccessGain>();
        foreach (var path in request.Paths ?? [])
        {
            if (
                !paths.TryResolve(path, out var full)
                || !Directory.Exists(full)
                || paths.ToRelative(full) is not { Length: > 0 } folder
                || state.Check(paths, folder, Rights.MoveFiles) != PathVerdict.Allowed
            )
            {
                continue;
            }

            var name = folder.Split('/')[^1];
            var move = new FolderMove(folder, target.Length == 0 ? name : $"{target}/{name}");
            var compared = await rules.CompareMoveAsync(tenant.Id, move, cancellationToken);
            foreach (var change in compared.Value?.Where(c => c.Gains) ?? [])
            {
                var who = change.Principal.GroupId is { } groupId
                    ? groups.TryGetValue(groupId, out var group)
                        ? group.BuiltIn == BuiltInGroup.Guests
                            ? "Visitors"
                            : group.Name
                        : "A group"
                    : (await accounts.GetUserAsync(change.Principal.UserId!.Value, cancellationToken)) is { } user
                        ? user.DisplayName ?? user.UserName
                        : "An account";
                gains.Add(
                    new AccessGain(
                        folder,
                        who,
                        change.Principal.GroupId is not null,
                        change.Before ?? FolderLevel.Hidden,
                        change.After ?? FolderLevel.Hidden
                    )
                );
            }
        }
        return TypedResults.Ok(new MoveCheck(gains));
    }

    private static async Task<Results<Accepted<FileJobView>, ForbidHttpResult, ValidationProblem>> StartJobAsync(
        [AsParameters] FileJobServices services,
        FileJobRequest request
    )
    {
        var (jobs, _, _, _, _, _, current) = services;
        var state = await current.GetAsync();
        if (state.Tenant is not { } tenant)
            return TypedResults.Forbid();
        if (request.Kind is FileJobKind.Extract or FileJobKind.Compress)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["kind"] =
                    [
                        "Archives are extracted through api/files/jobs/extract, made through api/files/jobs/compress.",
                    ],
                }
            );
        }

        if (!state.Has(request.Kind == FileJobKind.Move ? Rights.MoveFiles : Rights.CopyFiles))
            return TypedResults.Forbid();
        if (request.Paths is not { Count: > 0 } || request.Paths.Count > MaxDeletePaths)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = [$"Name 1 to {MaxDeletePaths} files or folders."] }
            );
        }
        // Every item is checked as the job reaches it, with the person's access then.
        var access = services.AccessFor(tenant, state);
        var view = jobs.Start(request, Actor(state), access);
        return TypedResults.Accepted(ApiRoutes.Link($"files/jobs/{view.Id}"), view);
    }

    private static async Task<Results<Accepted<FileJobView>, ForbidHttpResult, ValidationProblem>> CompressAsync(
        [AsParameters] FileJobServices services,
        CompressRequest request
    )
    {
        var (jobs, _, _, _, _, _, current) = services;
        var state = await current.GetAsync();
        if (state.Tenant is not { } tenant || !state.Has(Rights.CompressFiles))
            return TypedResults.Forbid();
        if (request.Paths is not { Count: > 0 } || request.Paths.Count > Archives.MaxItems)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = [$"Name 1 to {Archives.MaxItems:N0} files or folders."] }
            );
        }

        if (request.Target is null)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["target"] = ["Name the folder the zip goes into."] }
            );
        }

        if (request.Level is < 0 or > 9)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["level"] = ["A level is 0 (stored) to 9 (smallest)."] }
            );
        }

        if (request.Password is { Length: > MaxPasswordLength })
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["password"] = [$"At most {MaxPasswordLength} characters."] }
            );
        }
        // Every item is checked as the job reaches it, with the person's access then.
        var access = services.AccessFor(tenant, state);
        var view = jobs.Start(
            new FileJobRequest(
                FileJobKind.Compress,
                request.Paths,
                request.Target,
                request.Conflicts,
                Name: request.Name,
                Level: request.Level,
                SkipCompressed: request.SkipCompressed
            ),
            Actor(state),
            access,
            request.Password
        );
        return TypedResults.Accepted(ApiRoutes.Link($"files/jobs/{view.Id}"), view);
    }

    private static async Task<Ok<IReadOnlyList<FileJobView>>> ListJobsAsync(JobBoard jobs, CurrentAccess current) =>
        TypedResults.Ok(jobs.List((await current.GetAsync()).User?.Id ?? -1));

    private static async Task<Results<Ok<FileJobView>, NotFound>> GetJobAsync(
        JobBoard jobs,
        CurrentAccess current,
        int id
    ) =>
        jobs.Find(id) is { } job && IsOwner(job, await current.GetAsync())
            ? TypedResults.Ok(job)
            : TypedResults.NotFound();

    /// <summary>
    /// The caller started the job. A job of no account is nobody's to reach: two callers without one would otherwise
    /// match (<c>null == null</c>). Guests can't hold a job's rights anyway (<c>GuestAllowed</c> false, audit B13).
    /// </summary>
    private static bool IsOwner(FileJobView job, AccessState state) => state.User is { } user && job.OwnerId == user.Id;

    private static async Task<Results<NoContent, NotFound, Conflict>> AnswerJobAsync(
        JobBoard jobs,
        CurrentAccess current,
        int id,
        JobAnswer answer
    )
    {
        if (jobs.Find(id) is not { } job || !IsOwner(job, await current.GetAsync()))
            return TypedResults.NotFound();
        return jobs.Answer(id, answer.Choice, answer.ForAll) ? TypedResults.NoContent() : TypedResults.Conflict();
    }

    private static async Task<Results<NoContent, NotFound>> CancelJobAsync(
        JobBoard jobs,
        CurrentAccess current,
        int id,
        CancellationToken cancellationToken
    )
    {
        if (jobs.Find(id) is not { } job || !IsOwner(job, await current.GetAsync()))
            return TypedResults.NotFound();
        jobs.Cancel(id);
        return TypedResults.NoContent();
    }
}
