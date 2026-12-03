using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.SessionCookies;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>
/// A sync job's run started by its schedule (agents/docs/features/sync-jobs.md#schedules): the run route's own code,
/// in a request of no client made for the job's owner in this library (<see cref="Owner"/>), so the
/// run has the owner's rights as if they had pressed Run. A refusal (the owner gone, no longer allowed, a connection
/// to sign in to again) is a failed run of the task history saying why, which the change feed tells those who see the
/// tasks.
/// </summary>
internal sealed class ScheduledSyncRuns(
    IServiceProvider application,
    IServiceProvider library,
    int tenantId,
    ILogger<ScheduledSyncRuns> logger
) : IScheduledSyncRuns
{
    public async Task<TaskStartResult> StartAsync(int jobId, int scheduleId, CancellationToken cancellationToken)
    {
        var job = await library.GetRequiredService<SyncJobStore>().GetAsync(jobId, cancellationToken);
        if (job is null)
            return await RefusedAsync($"job {jobId}", scheduleId, "The job is gone.");

        await using var scope = application.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var response = new ScheduledResponse();
        var context = new DefaultHttpContext { User = Owner(job.OwnerId), RequestAborted = cancellationToken };
        context.Features.Set<IHttpResponseFeature>(response);
        context.RequestServices = new TenantRequestServices(scope.ServiceProvider, library);
        accessor.HttpContext = context;
        try
        {
            var answer = await RunAsOwnerAsync(job.Id, context, scheduleId);
            if (answer is IStatusCodeHttpResult { StatusCode: StatusCodes.Status202Accepted })
                return TaskStartResult.Started;
            if (answer is ProblemHttpResult { ProblemDetails.Type: SyncJobEndpoints.JobRunningType })
                return TaskStartResult.AlreadyRunning;
            return await RefusedAsync(job.Name, scheduleId, SyncRefusals.Describe(answer));
        }
        finally
        {
            // The run keeps the flow it was started in: it must not see this request any more (as after a real one).
            accessor.HttpContext = null;
            await response.CompleteAsync();
        }
    }

    /// <summary>The owner's state checked first (a request of no account would be a visitor's), then the
    /// route.</summary>
    private static async Task<IResult> RunAsOwnerAsync(int jobId, HttpContext context, int scheduleId)
    {
        var services = context.RequestServices;
        var state = await services.GetRequiredService<CurrentAccess>().GetAsync();
        if (state.User is null || state.TenantId != context.User.TenantId())
        {
            return TypedResults.Problem(
                "Its owner's account is gone or turned off, or no longer reaches this space.",
                statusCode: StatusCodes.Status403Forbidden
            );
        }
        if (!state.Has(Rights.ManageSync))
        {
            return TypedResults.Problem(
                "Its owner may no longer manage sync jobs.",
                statusCode: StatusCodes.Status403Forbidden
            );
        }

        var route = ActivatorUtilities.CreateInstance<SyncRouteServices>(services);
        var connections = ActivatorUtilities.CreateInstance<ConnectionFileServices>(services, context);
        var transfers = ActivatorUtilities.CreateInstance<TransferServices>(services);
        var sync = route.With(connections, transfers);
        return await SyncJobEndpoints.StartRunAsync(
            jobId,
            new SyncRunQuery(DryRun: false, AllowDeletes: false),
            sync,
            TaskTrigger.Schedule,
            scheduleId
        );
    }

    private async Task<TaskStartResult> RefusedAsync(string name, int scheduleId, string reason)
    {
        logger.LogWarning("The sync job {Job} was not run by schedule {Schedule}: {Reason}", name, scheduleId, reason);
        var history = library.GetRequiredService<TaskHistory>();
        var run = history.Begin(BackgroundTaskKind.Sync, name, TaskTrigger.Schedule, scheduleId);
        await run.CompleteAsync(TaskOutcome.Failed, $"Not run. {reason}");
        return TaskStartResult.Unavailable;
    }

    /// <summary>Who the request is: the job's owner, working in this library.</summary>
    private ClaimsPrincipal Owner(int ownerId) =>
        new(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, ownerId.ToString(CultureInfo.InvariantCulture)),
                    new Claim(SfeSession.TenantClaim, tenantId.ToString(CultureInfo.InvariantCulture)),
                ],
                "SyncSchedule"
            )
        );

    /// <summary>What the route registers to dispose with its answer, disposed once the run has started.</summary>
    private sealed class ScheduledResponse : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _completed = [];

        public override void OnCompleted(Func<object, Task> callback, object state) =>
            _completed.Add((callback, state));

        public async Task CompleteAsync()
        {
            foreach (var (callback, state) in Enumerable.Reverse(_completed))
                await callback(state);
        }
    }
}
