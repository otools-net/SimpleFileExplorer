using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>Background tasks (<c>api/tasks</c>): started, stopped, scheduled, their history.</summary>
public static class TaskEndpoints
{
    private const string GetTasksDescription = """
        Tasks: `scan`, `trickplay`, `similarVideos`, `thumbnails`. `automaticNextRun` is when a task runs by
        itself next (trickplay's periodic check), whatever the schedules. Weekly schedules follow the clock of
        the server's `timeZone`.
        """;

    private const string StartTaskDescription =
        "A scan covers `path` (relative to the library root; empty: the whole library). "
        + "409 when it already runs, or is turned off; a trickplay pass asked for while one runs follows "
        + "it (202).";

    private const string CancelTaskDescription = """
        A scan keeps what it indexed so far. Trickplay stops its pass and the player's queue (the periodic
        passes go on). Thumbnails drops the renders running and waiting. 409 when it wasn't running.
        """;

    private static readonly string GetTaskRunsDescription =
        $"Optionally of one `task`. Pages of `limit` runs (default {TaskHistory.DefaultPageSize}, "
        + $"at most {TaskHistory.MaxPageSize}); pass `next` as `before` for the following page.";

    /// <summary>Maps the task routes (<c>/tasks</c>…).</summary>
    public static RouteGroupBuilder MapTaskEndpoints(this RouteGroupBuilder api)
    {
        var tasks = api.MapGroup("/tasks").WithTags("Tasks");

        tasks
            .MapGet("/", OverviewAsync)
            .RequireRight(Rights.ViewTasks)
            .WithName("GetTasks")
            .WithSummary("The background tasks with their state and last run, the schedules with their next run.")
            .WithDescription(GetTasksDescription);

        tasks
            .MapPost("/{task}/start", StartAsync)
            .RequireRight(Rights.RunTasks)
            .FolderScoped("a task on a folder (a scan) needs index.scan there")
            .WithName("StartTask")
            .WithSummary("Starts a task now (thumbnails can't be started: listings ask for them).")
            .WithDescription(StartTaskDescription);

        tasks
            .MapPost("/{task}/cancel", CancelAsync)
            .RequireRight(Rights.RunTasks)
            .WithName("CancelTask")
            .WithSummary("Stops a running task.")
            .WithDescription(CancelTaskDescription);

        MapSchedules(tasks);

        MapRuns(tasks);

        return api;
    }

    /// <summary>The schedules of the background tasks.</summary>
    private static void MapSchedules(RouteGroupBuilder tasks)
    {
        tasks
            .MapPost("/schedules", CreateScheduleAsync)
            .RequireRight(Rights.ScheduleTasks)
            .FolderScoped("a schedule's folder must be one the subject sees")
            .WithName("CreateTaskSchedule")
            .WithSummary("Schedules a task: once, every N minutes from a start, or on days of the week at a time.");

        tasks
            .MapPut("/schedules/{id:int}", UpdateScheduleAsync)
            .RequireRight(Rights.ScheduleTasks)
            .FolderScoped("a schedule's folder must be one the subject sees")
            .WithName("UpdateTaskSchedule")
            .WithSummary("Changes a schedule; its next run is worked out again from now.");

        tasks
            .MapDelete("/schedules/{id:int}", DeleteScheduleAsync)
            .RequireRight(Rights.ScheduleTasks)
            .WithName("DeleteTaskSchedule")
            .WithSummary("Deletes a schedule; its past runs stay in the history.");

        tasks
            .MapPost("/schedules/preview", PreviewSchedule)
            .FolderScoped("only works out run times: the folder is checked when the schedule is saved")
            .RequireRight(Rights.ScheduleTasks)
            .WithName("PreviewTaskSchedule")
            .WithSummary("The next runs of a schedule being edited, or its validation errors.");
    }

    /// <summary>The history of task runs.</summary>
    private static void MapRuns(RouteGroupBuilder tasks)
    {
        tasks
            .MapGet("/runs", RunsAsync)
            .RequireRight(Rights.ViewTasks)
            .WithName("GetTaskRuns")
            .WithSummary("Runs of the background tasks, newest first, without their logs.")
            .WithDescription(GetTaskRunsDescription);

        tasks
            .MapGet("/runs/{id:long}", RunAsync)
            .RequireRight(Rights.ViewTasks)
            .WithName("GetTaskRun")
            .WithSummary("A run with its log (live while it runs).");

        tasks
            .MapDelete("/runs", ClearRunsAsync)
            .RequireRight(Rights.ScheduleTasks)
            .WithName("ClearTaskRuns")
            .WithSummary("Deletes the history of finished runs.");
    }

    private static async Task<Ok<TaskOverview>> OverviewAsync(
        BackgroundTasks tasks,
        TaskScheduleService schedules,
        IOptionsMonitor<SfeOptions> options,
        CancellationToken cancellationToken
    ) =>
        TypedResults.Ok(
            new TaskOverview(
                await tasks.DescribeAsync(cancellationToken),
                await schedules.ListAsync(cancellationToken),
                DateTimeOffset.Now,
                schedules.TimeZoneId,
                options.CurrentValue.Tasks.LogRetentionDays
            )
        );

    private static async Task<Results<Accepted<TaskActionResult>, Conflict<TaskActionResult>, NotFound>> StartAsync(
        [AsParameters] TaskServices services,
        string task,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (tasks, _, paths, current) = services;
        if (!TryParseTask(task, out var kind) || !BackgroundTasks.IsListed(kind))
            return TypedResults.NotFound();
        // A task on a folder (a scan) runs only where the subject may scan.
        if (
            !string.IsNullOrEmpty(path)
            && (await current.GetAsync()).Check(paths, path, Rights.Scan) != PathVerdict.Allowed
        )
        {
            return TypedResults.NotFound();
        }

        var result = tasks.Start(kind, path, TaskTrigger.Manual);
        var body = new TaskActionResult(result, await DescribeAsync(tasks, kind, cancellationToken));
        return
            result == TaskStartResult.Started
            || (result == TaskStartResult.AlreadyRunning && kind == BackgroundTaskKind.Trickplay)
            ? TypedResults.Accepted(ApiRoutes.Location("tasks"), body)
            : TypedResults.Conflict(body);
    }

    private static async Task<Results<Accepted<TaskInfo>, Conflict<TaskInfo>, NotFound>> CancelAsync(
        BackgroundTasks tasks,
        string task,
        CancellationToken cancellationToken
    )
    {
        if (!TryParseTask(task, out var kind) || !BackgroundTasks.IsListed(kind))
            return TypedResults.NotFound();
        var cancelled = tasks.Cancel(kind);
        var info = await DescribeAsync(tasks, kind, cancellationToken);
        return cancelled ? TypedResults.Accepted(ApiRoutes.Location("tasks"), info) : TypedResults.Conflict(info);
    }

    /// <summary>A task by its name, in any case (the API sends camelCase); numbers are refused.</summary>
    private static bool TryParseTask(string name, out BackgroundTaskKind task) =>
        Enum.TryParse(name, ignoreCase: true, out task) && Enum.IsDefined(task) && !char.IsDigit(name[0]);

    private static async Task<TaskInfo> DescribeAsync(
        BackgroundTasks tasks,
        BackgroundTaskKind task,
        CancellationToken cancellationToken
    ) => (await tasks.DescribeAsync(cancellationToken)).First(t => t.Task == task);

    private static async Task<Results<Created<TaskScheduleView>, ValidationProblem>> CreateScheduleAsync(
        TaskScheduleService schedules,
        LibraryPaths paths,
        CurrentAccess current,
        TaskScheduleInput input,
        CancellationToken cancellationToken
    )
    {
        if (await RefusedAsync(paths, current, input) is { } unseen)
            return unseen;
        var (view, errors) = await schedules.CreateAsync(input, cancellationToken);
        return view is null
            ? TypedResults.ValidationProblem(errors!)
            : TypedResults.Created(ApiRoutes.Location($"tasks/schedules/{view.Id}"), view);
    }

    private static async Task<Results<Ok<TaskScheduleView>, NotFound, ValidationProblem>> UpdateScheduleAsync(
        [AsParameters] TaskServices services,
        int id,
        TaskScheduleInput input,
        CancellationToken cancellationToken
    )
    {
        var (_, schedules, paths, current) = services;
        if (await RefusedAsync(paths, current, input) is { } unseen)
            return unseen;
        var (found, view, errors) = await schedules.UpdateAsync(id, input, cancellationToken);
        return !found ? TypedResults.NotFound()
            : view is null ? TypedResults.ValidationProblem(errors!)
            : TypedResults.Ok(view);
    }

    /// <summary>
    /// A schedule's folder must be one the subject sees: answered as an invalid folder otherwise; a sync job's
    /// schedule needs <c>sync.manage</c>.
    /// </summary>
    private static async Task<ValidationProblem?> RefusedAsync(
        LibraryPaths paths,
        CurrentAccess current,
        TaskScheduleInput input
    )
    {
        var state = await current.GetAsync();
        if (input.Task == BackgroundTaskKind.Sync && !state.Has(Rights.ManageSync))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["task"] = ["Only those who manage sync jobs can schedule them."] }
            );
        }
        var noFolder = input.Task != BackgroundTaskKind.Scan || string.IsNullOrEmpty(input.Path);
        return noFolder || state.At(paths, input.Path!) is { IsVisible: true }
            ? null
            : TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["path"] = ["This is not a folder of the library."] }
            );
    }

    private static async Task<Results<NoContent, NotFound>> DeleteScheduleAsync(
        TaskScheduleService schedules,
        int id,
        CancellationToken cancellationToken
    ) => await schedules.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static Results<Ok<SchedulePreview>, ValidationProblem> PreviewSchedule(
        TaskScheduleService schedules,
        TaskScheduleInput input
    )
    {
        var (runs, errors) = schedules.Preview(input);
        return runs is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(new SchedulePreview(runs));
    }

    private static async Task<Results<Ok<TaskRunPage>, NotFound>> RunsAsync(
        TaskHistory history,
        string? task,
        long? before,
        int? limit,
        CancellationToken cancellationToken
    )
    {
        BackgroundTaskKind? kind = null;
        if (!string.IsNullOrEmpty(task))
        {
            if (!TryParseTask(task, out var parsed))
                return TypedResults.NotFound();
            kind = parsed;
        }

        return TypedResults.Ok(await history.ListAsync(kind, before, limit, cancellationToken));
    }

    private static async Task<Results<Ok<TaskRunDetails>, NotFound>> RunAsync(
        TaskHistory history,
        long id,
        CancellationToken cancellationToken
    ) => await history.GetAsync(id, cancellationToken) is { } run ? TypedResults.Ok(run) : TypedResults.NotFound();

    private static async Task<NoContent> ClearRunsAsync(TaskHistory history, CancellationToken cancellationToken)
    {
        await history.ClearAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
