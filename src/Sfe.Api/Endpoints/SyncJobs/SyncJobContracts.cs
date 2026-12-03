using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>A saved sync job, with its run when one goes on.</summary>
/// <param name="Id">The job's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Source">The folder copied: a <c>connection</c> (null: the library) and a <c>path</c> there.</param>
/// <param name="Target">The folder it is copied into.</param>
/// <param name="Mode"><c>copy</c> (the changes) or <c>mirror</c> (also deleting what the source no longer has).</param>
/// <param name="ForGoodAllowed">Ticked: what the job replaces or deletes at a target without a trash is gone.</param>
/// <param name="Exclusions">Name patterns left out at both sides.</param>
/// <param name="DeleteLimitPercent">A mirror deletes nothing past this share of the target's files; null: 50.</param>
/// <param name="DeleteLimitCount">A mirror deletes nothing past this many files; null: no such limit.</param>
/// <param name="LastSourceFiles">The source's files its last full run saw (found empty after: no deletes).</param>
/// <param name="OwnerId">The account that saved it.</param>
/// <param name="Created">When it was saved first.</param>
/// <param name="Updated">When it was last changed.</param>
/// <param name="LastRun">When its last run ended; null before the first.</param>
/// <param name="LastSummary">How its last run went, in a sentence.</param>
/// <param name="Run">Its run going on; null when it doesn't run.</param>
/// <param name="Schedules">How many schedules run it (Administration › Background tasks › Schedules).</param>
/// <param name="NextRun">The soonest run of those schedules; null when none will run.</param>
public sealed record SyncJobView(
    int Id,
    string Name,
    SyncPlace Source,
    SyncPlace Target,
    SyncMode Mode,
    bool ForGoodAllowed,
    IReadOnlyList<string> Exclusions,
    int? DeleteLimitPercent,
    int? DeleteLimitCount,
    long? LastSourceFiles,
    int OwnerId,
    DateTimeOffset Created,
    DateTimeOffset Updated,
    DateTimeOffset? LastRun,
    string? LastSummary,
    SyncRunView? Run,
    int Schedules,
    DateTimeOffset? NextRun
)
{
    /// <summary>The view of <paramref name="job"/>.</summary>
    /// <param name="job">The job as stored.</param>
    /// <param name="run">Its run going on; null when none.</param>
    /// <param name="schedules">The space's schedules (those of other jobs and tasks are passed over).</param>
    public static SyncJobView Of(SyncJob job, SyncRunView? run, IReadOnlyList<TaskScheduleView> schedules)
    {
        var own = schedules.Where(s => s.Task == BackgroundTaskKind.Sync && s.JobId == job.Id).ToList();
        return new(
            job.Id,
            job.Name,
            new SyncPlace(job.SourceConnectionId, job.SourcePath),
            new SyncPlace(job.TargetConnectionId, job.TargetPath),
            job.Mode,
            job.ForGoodAllowed,
            SyncExclusions.Split(job.Exclusions),
            job.DeleteLimitPercent,
            job.DeleteLimitCount,
            job.LastSourceFiles,
            job.OwnerId,
            Utc(job.Created),
            Utc(job.Updated),
            job.LastRun is { } last ? Utc(last) : null,
            job.LastSummary,
            run,
            own.Count,
            own.Select(s => s.NextRun).Where(next => next is not null).Min()
        );
    }

    private static DateTimeOffset Utc(DateTime date) => new(DateTime.SpecifyKind(date, DateTimeKind.Utc));
}
