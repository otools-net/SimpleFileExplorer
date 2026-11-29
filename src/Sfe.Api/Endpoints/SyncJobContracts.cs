using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Sync;

namespace Otools.Net.Sfe.Api.Endpoints;

/// <summary>A saved sync job, with its run when one goes on.</summary>
/// <param name="Source">The folder copied: a <c>connection</c> (null: the library) and a <c>path</c> there.</param>
/// <param name="Target">The folder it is copied into.</param>
/// <param name="ForGoodAllowed">Ticked: what the job replaces at a target without a trash is gone.</param>
/// <param name="OwnerId">The account that saved it.</param>
/// <param name="LastRun">When its last run ended; null before the first.</param>
/// <param name="LastSummary">How its last run went, in a sentence.</param>
/// <param name="Run">Its run going on; null when it doesn't run.</param>
public sealed record SyncJobView(
    int Id,
    string Name,
    SyncPlace Source,
    SyncPlace Target,
    SyncMode Mode,
    bool ForGoodAllowed,
    int OwnerId,
    DateTimeOffset Created,
    DateTimeOffset Updated,
    DateTimeOffset? LastRun,
    string? LastSummary,
    SyncRunView? Run
)
{
    public static SyncJobView Of(SyncJob job, SyncRunView? run) =>
        new(
            job.Id,
            job.Name,
            new SyncPlace(job.SourceConnectionId, job.SourcePath),
            new SyncPlace(job.TargetConnectionId, job.TargetPath),
            job.Mode,
            job.ForGoodAllowed,
            job.OwnerId,
            Utc(job.Created),
            Utc(job.Updated),
            job.LastRun is { } last ? Utc(last) : null,
            job.LastSummary,
            run
        );

    private static DateTimeOffset Utc(DateTime date) => new(DateTime.SpecifyKind(date, DateTimeKind.Utc));
}
