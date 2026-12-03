using System.Collections.Concurrent;
using System.Text.Json;
using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>
/// Saved sync jobs (agents/docs/features/sync-jobs.md): a folder's changes copied to another place, the library or a
/// connection, or the folder mirrored there; run by hand or by a schedule (<see cref="ScheduledSyncRuns"/>), or tried
/// first (a dry run). Administrators only (<c>sync.manage</c>); a run copies with the rights of the account running it
/// (a schedule's: the job's owner), as a transfer does.
/// </summary>
public static class SyncJobEndpoints
{
    /// <summary>The problem type of a change asked while the job runs, or a run asked while it runs already.</summary>
    public const string JobRunningType = ProblemTypes.JobRunning;

    private const string SaveDescription = """
        `source` and `target`: a `connection` (null: the library) and a folder `path` there (empty: the root), not one
        inside the other. `mode`: `copy` (new and changed files copied, nothing deleted) or `mirror` (also deletes
        at the target what the source no longer has, to its trash, after the walk). `exclusions`: name patterns left
        out at both sides (`*`, `?`, `**`; with a `/`, a path from the job's folders). `deleteLimitPercent` (1–100,
        default 50, from 10 files on) and `deleteLimitCount`: past them a mirror run deletes nothing. A target
        connection without a trash (WebDAV, SFTP, FTP…) needs `forGoodAllowed`: the files the job replaces or deletes
        there are gone for good. A connection the caller may not use answers 404, one it only reads 403 as a target,
        409 when it cannot be opened (sign in again). Changing a job's folders forgets what it wrote (the next run
        compares the files again, taking those already the same as its own); any change forgets its dry run.
        """;

    private const string RunDescription = """
        Starts a run in the background (202 with the job and its `run`, followed through `api/sync-jobs/{id}`): the
        source walked folder by folder; a file missing at the target is copied, one changed at the source since the job
        wrote it is replaced (the old one to the target's trash), one changed at the target since is left alone and
        counted as a conflict, one already the same (size, and content hash when both sides give the same kind) is
        taken as the job's. Files are verified as transfers verify them. A mirror then deletes what the source no longer
        has, unless a source folder could not be read or a guard holds the deletes (the source empty while the last run
        saw files, more than the job's limits): `allowDeletes` lets them go past the guards. `dryRun` writes nothing
        and lists what the run would do (`api/sync-jobs/{id}/dry-run`). The places are checked again as the job is
        saved; 409 while it runs already. Its end is in the task history (task `sync`) and the job's `lastSummary`
        (a dry run's with its list).
        """;

    /// <summary>Maps the sync job routes (<c>/sync-jobs</c>…).</summary>
    public static RouteGroupBuilder MapSyncJobEndpoints(this RouteGroupBuilder api)
    {
        var jobs = api.MapGroup("/sync-jobs").WithTags("Sync jobs");
        jobs.MapGet("/", ListAsync)
            .RequireRight(Rights.ManageSync)
            .Produces<List<SyncJobView>>()
            .WithName("GetSyncJobs")
            .WithSummary("The space's sync jobs, with their runs going on.");
        jobs.MapGet("/{id:int}", GetAsync)
            .RequireRight(Rights.ManageSync)
            .Produces<SyncJobView>()
            .WithName("GetSyncJob")
            .WithSummary("A sync job, with its run going on.");
        jobs.MapPost("/", CreateAsync)
            .RequireRight(Rights.ManageSync)
            .RequireRateLimiting(RequestLimits.Connections)
            .FolderScoped("the target folder by its folder rules, as a transfer's")
            .Produces<SyncJobView>(StatusCodes.Status201Created)
            .WithName("CreateSyncJob")
            .WithSummary("Saves a sync job.")
            .WithDescription(SaveDescription);
        jobs.MapPut("/{id:int}", UpdateAsync)
            .RequireRight(Rights.ManageSync)
            .RequireRateLimiting(RequestLimits.Connections)
            .FolderScoped("the target folder by its folder rules, as a transfer's")
            .Produces<SyncJobView>()
            .WithName("UpdateSyncJob")
            .WithSummary("Changes a sync job (409 while it runs).")
            .WithDescription(SaveDescription);
        jobs.MapDelete("/{id:int}", DeleteAsync)
            .RequireRight(Rights.ManageSync)
            .WithName("DeleteSyncJob")
            .WithSummary("Deletes a sync job and its record of what it wrote (409 while it runs); its files stay.");
        MapRuns(jobs);
        return api;
    }

    private static void MapRuns(RouteGroupBuilder jobs)
    {
        jobs.MapPost("/{id:int}/run", RunAsync)
            .RequireRight(Rights.ManageSync)
            .RequireRateLimiting(RequestLimits.Connections)
            .FolderScoped("files.copy at each item on the library's side, as a transfer; the connection's access")
            .Produces<SyncJobView>(StatusCodes.Status202Accepted)
            .WithName("RunSyncJob")
            .WithSummary("Runs a sync job now, in the background.")
            .WithDescription(RunDescription);
        jobs.MapGet("/{id:int}/dry-run", DryRunAsync)
            .RequireRight(Rights.ManageSync)
            .Produces<SyncDryRunPage>()
            .WithName("GetSyncJobDryRun")
            .WithSummary("A page of the job's last dry run: what it would copy, replace, delete or leave alone.")
            .WithDescription(
                "Paged by `after` (the page's `next`, null at the end); 404 when the job has no dry run (or it "
                    + "changed since)."
            );
        jobs.MapPost("/{id:int}/cancel", Cancel)
            .RequireRight(Rights.ManageSync)
            .WithName("CancelSyncJob")
            .WithSummary("Stops a sync job's run after the file it writes (409 when it doesn't run).");
    }

    private static async Task<IResult> ListAsync(
        SyncJobStore store,
        SyncRunner runner,
        TaskScheduleService schedules,
        CancellationToken cancellationToken
    )
    {
        var jobs = await store.ListAsync(cancellationToken);
        var all = await schedules.ListAsync(cancellationToken);
        return TypedResults.Ok(jobs.Select(job => SyncJobView.Of(job, runner.Status(job.Id), all)).ToList());
    }

    private static async Task<IResult> GetAsync(
        int id,
        SyncJobStore store,
        SyncRunner runner,
        TaskScheduleService schedules,
        CancellationToken cancellationToken
    ) =>
        await store.GetAsync(id, cancellationToken) is { } job
            ? TypedResults.Ok(SyncJobView.Of(job, runner.Status(id), await schedules.ListAsync(cancellationToken)))
            : TypedResults.NotFound();

    private static async Task<IResult> CreateAsync(
        SyncJobInput input,
        [AsParameters] SyncRouteServices services,
        [AsParameters] ConnectionFileServices connections,
        [AsParameters] TransferServices transfers,
        CancellationToken cancellationToken
    )
    {
        var sync = services.With(connections, transfers);
        var state = await sync.Connections.Current.GetAsync();
        if (await CheckAsync(input, sync, cancellationToken) is { } refused)
            return refused;
        var (job, errors) = await sync.Store.CreateAsync(input, state.User!.Id, cancellationToken);
        return job is null
            ? TypedResults.ValidationProblem(errors!)
            : TypedResults.Created(ApiRoutes.Link($"sync-jobs/{job.Id}"), SyncJobView.Of(job, null, []));
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        SyncJobInput input,
        [AsParameters] SyncRouteServices services,
        [AsParameters] ConnectionFileServices connections,
        [AsParameters] TransferServices transfers
    )
    {
        var sync = services.With(connections, transfers);
        var token = connections.Context.RequestAborted;
        if (sync.Runner.IsRunning(id))
            return Running();
        if (await sync.Store.GetAsync(id, token) is null)
            return TypedResults.NotFound();
        if (await CheckAsync(input, sync, token) is { } refused)
            return refused;
        var (job, errors) = await sync.Store.UpdateAsync(id, input, token);
        if (errors is not null)
            return TypedResults.ValidationProblem(errors);
        services.Files.ForgetDryRun(id);
        return job is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(SyncJobView.Of(job, null, await sync.Schedules.ListAsync(token)));
    }

    private static async Task<IResult> DeleteAsync(
        int id,
        SyncJobStore store,
        SyncRunner runner,
        SyncFiles files,
        CancellationToken cancellationToken
    )
    {
        if (runner.IsRunning(id))
            return Running();
        if (!await store.DeleteAsync(id, cancellationToken))
            return TypedResults.NotFound();
        files.Forget(id);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DryRunAsync(
        int id,
        [AsParameters] SyncDryRunQuery query,
        SyncJobStore store,
        SyncFiles files,
        CancellationToken cancellationToken
    )
    {
        var list = files.DryRunList(id);
        if (await store.GetAsync(id, cancellationToken) is null || !File.Exists(list))
            return TypedResults.NotFound();
        var limit = Math.Clamp(query.Limit ?? 200, 1, 1000);
        var (items, next) = await SyncLines.PageAsync<SyncListItem>(list, query.After ?? 0, limit, cancellationToken);
        var end = await DryRunEndAsync(files.DryRunEnd(id), cancellationToken);
        return TypedResults.Ok(new SyncDryRunPage(end?.Ended, end?.Summary, items, next));
    }

    private static async Task<SyncDryRunEnd?> DryRunEndAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<SyncDryRunEnd>(stream, SyncLines.Json, cancellationToken);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // Running still, or never ended.
        }
    }

    private static IResult Cancel(int id, SyncRunner runner) =>
        runner.Cancel(id)
            ? TypedResults.Accepted((string?)null)
            : TypedResults.Problem("The job is not running.", statusCode: StatusCodes.Status409Conflict);

    private static Task<IResult> RunAsync(
        int id,
        [AsParameters] SyncRunQuery query,
        [AsParameters] SyncRouteServices services,
        [AsParameters] ConnectionFileServices connections,
        [AsParameters] TransferServices transfers
    ) => StartRunAsync(id, query, services.With(connections, transfers), TaskTrigger.Manual, null);

    /// <summary>
    /// Starts job <paramref name="id"/>'s run as the route does (by hand, or for <paramref name="scheduleId"/>): 404,
    /// 409 while it runs, the places checked again; 202 when started.
    /// </summary>
    internal static async Task<IResult> StartRunAsync(
        int id,
        SyncRunQuery query,
        SyncServices sync,
        TaskTrigger trigger,
        int? scheduleId
    )
    {
        var token = sync.Connections.Context.RequestAborted;
        if (await sync.Store.GetAsync(id, token) is not { } job)
            return TypedResults.NotFound();
        if (sync.Runner.IsRunning(id))
            return Running();
        var input = new SyncJobInput(
            job.Name,
            new SyncPlace(job.SourceConnectionId, job.SourcePath),
            new SyncPlace(job.TargetConnectionId, job.TargetPath),
            job.Mode,
            job.ForGoodAllowed
        );
        var sides = Opening(sync, token);
        if (await CheckPlacesAsync(input, sides, sync) is { } refused)
            return refused;
        return await StartAsync(job, sides, sync, query, (trigger, scheduleId));
    }

    /// <summary>The words, then the places: usable, the target written to, its trash or the tick.</summary>
    private static async Task<IResult?> CheckAsync(
        SyncJobInput input,
        SyncServices sync,
        CancellationToken cancellationToken
    )
    {
        if (SyncJobStore.Check(input) is { } errors)
            return TypedResults.ValidationProblem(errors);
        return await CheckPlacesAsync(input, Opening(sync, cancellationToken), sync);
    }

    private static async Task<IResult?> CheckPlacesAsync(SyncJobInput input, TransferOpening sides, SyncServices sync)
    {
        var state = await sync.Connections.Current.GetAsync();
        var connected = input.Source!.Connection is not null || input.Target!.Connection is not null;
        if (state.Tenant is null || !state.Has(Rights.CopyFiles) || connected && !state.Has(Rights.UseConnections))
            return TypedResults.Forbid();
        if (await sides.CheckAsync(input.Source.Connection, write: false) is { } fromAnswer)
            return fromAnswer;
        if (await sides.CheckAsync(input.Target!.Connection, write: true, input.Target.Path ?? "") is { } toAnswer)
            return toAnswer;
        if (!sides.HasTrash(input.Target.Connection) && !input.ForGoodAllowed)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["forGoodAllowed"] =
                    [
                        "This connection has no trash: tick that the files the job replaces or deletes there are gone "
                            + "for good.",
                    ],
                }
            );
        }
        return null;
    }

    /// <summary>The run's own sides opened (for its lifetime), then the run started.</summary>
    private static async Task<IResult> StartAsync(
        Core.Data.SyncJob job,
        TransferOpening sides,
        SyncServices sync,
        SyncRunQuery query,
        (TaskTrigger Trigger, int? ScheduleId) startedBy
    )
    {
        var state = await sync.Connections.Current.GetAsync();
        var actor = FileEndpoints.Actor(state);
        var access = sync.Access.JobAccess(state.Tenant!, state.User?.Id, sync.Connections.Current.JobToken());
        var partials = new ConcurrentBag<string>();
        var (source, sourceAnswer) = await sides.OpenAsync(job.SourceConnectionId, actor, access, partials);
        if (source is null)
            return sourceAnswer!;
        var (target, targetAnswer) = await sides.OpenAsync(job.TargetConnectionId, actor, access, partials);
        if (target is null)
        {
            await source.DisposeAsync();
            return targetAnswer!;
        }

        var start = new SyncStart
        {
            Job = job,
            Source = source,
            Target = target,
            Actor = actor,
            Access = access,
            Partials = partials,
            SignInEnded = sides.SignInEnded,
            SourceText = sides.NameOf(job.SourceConnectionId) ?? "the library",
            TargetText = sides.NameOf(job.TargetConnectionId) ?? "the library",
            SourceNames = sides.ComparisonOf(job.SourceConnectionId),
            TargetNames = sides.ComparisonOf(job.TargetConnectionId),
            DryRun = query.DryRun == true,
            AllowDeletes = query.AllowDeletes == true,
            Trigger = startedBy.Trigger,
            ScheduleId = startedBy.ScheduleId,
        };
        if (sync.Runner.Start(start) is not { } run)
        {
            await source.DisposeAsync();
            await target.DisposeAsync();
            return Running();
        }
        var schedules = await sync.Schedules.ListAsync(CancellationToken.None);
        return TypedResults.Accepted(ApiRoutes.Link($"sync-jobs/{job.Id}"), SyncJobView.Of(job, run, schedules));
    }

    private static TransferOpening Opening(SyncServices sync, CancellationToken cancellationToken) =>
        new(sync.Connections, sync.Transfers, sync.Access, Rights.CopyFiles, cancellationToken);

    private static IResult Running() =>
        TypedResults.Problem(
            "The job is running: wait for its run to end, or cancel it.",
            statusCode: StatusCodes.Status409Conflict,
            type: JobRunningType
        );
}
